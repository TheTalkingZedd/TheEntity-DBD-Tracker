using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Tesseract;

namespace TheEntity;

/// <summary>
/// Scans right-to-left from the player banner to the red Bloodpoints triangle icon
/// so any balance (50, 115, 1 116, or 1 637 005) is cropped cleanly without touching Shards.
/// </summary>
public sealed class DbdResultAnalyzer : IDisposable
{
    // Search strip covering Shards + BP digits up to the left edge of the player banner (0.896)
    private const double StripLeft = 0.815;
    private const double StripTop = 0.046;
    private const double StripRight = 0.896;
    private const double StripBottom = 0.080;

    // Exact 1440p-calibrated box for the "MATCH / BLOODPOINTS EARNED" header
    private const double HeaderLeft = 0.045;
    private const double HeaderTop = 0.095;
    private const double HeaderRight = 0.285;
    private const double HeaderBottom = 0.165;

    private readonly TesseractEngine engine;
    private int? confirmedWalletBalance;

    public int? ConfirmedWalletBalance => confirmedWalletBalance;

    public DbdResultAnalyzer()
    {
        var tessdataPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TheEntity", "tessdata");
        Directory.CreateDirectory(tessdataPath);

        var trainedDataPath = Path.Combine(tessdataPath, "eng.traineddata");
        if (!File.Exists(trainedDataPath))
        {
            using var resource = Assembly.GetExecutingAssembly()
                .GetManifestResourceStream("TheEntity.tessdata.eng.traineddata")
                ?? throw new FileNotFoundException("Embedded English OCR data is missing from this build.");
            using var output = File.Create(trainedDataPath);
            resource.CopyTo(output);
        }

        engine = new TesseractEngine(tessdataPath, "eng", EngineMode.Default);
        engine.SetVariable("tessedit_char_whitelist", "0123456789, .");
        engine.SetVariable("classify_bln_numeric_mode", "1");
    }

    public void CommitWalletBalance(int newBalance) => confirmedWalletBalance = newBalance;

    public DbdAnalysis Analyze(byte[] pngBytes)
    {
        var source = LoadBitmap(pngBytes);

        if (!TryLocateRightAnchoredWalletBox(source, out var rect))
        {
            return new DbdAnalysis(false, null, null, "NOT_VISIBLE", null,
                "Bloodpoints wallet not visible (in match or loading screen).",
                false);
        }

        var walletCrop = new CroppedBitmap(source, rect);
        var raw = ReadScoreText(walletCrop, out var digits);
        int? walletBalance = ParseWalletBalance(digits);

        if (!walletBalance.HasValue)
        {
            return new DbdAnalysis(false, null, null, "NOT_VISIBLE", walletCrop,
                $"Wallet box anchored at [{rect.X},{rect.Y},{rect.Width}x{rect.Height}], but digits unreadable (OCR: '{raw}').",
                false);
        }

        bool isResultsScreen = DetectResultsHeader(source);
        var screenLabel = isResultsScreen ? "BLOODPOINTS EARNED" : "LOBBY / MENU";
        var detail = confirmedWalletBalance.HasValue
            ? $"[{screenLabel}] Wallet: {walletBalance.Value:N0} BP (Baseline: {confirmedWalletBalance.Value:N0} BP)."
            : $"[{screenLabel}] Wallet: {walletBalance.Value:N0} BP (Locking initial baseline...).";

        return new DbdAnalysis(true, "WALLET", walletBalance.Value, "Bloodpoints", walletCrop, detail, isResultsScreen);
    }

    /// <summary>
    /// Scans right-to-left from the player banner edge (0.896) to find the red BP triangle icon,
    /// isolating ONLY the Bloodpoints digits regardless of digit count (1 to 8 digits).
    /// </summary>
    private static bool TryLocateRightAnchoredWalletBox(BitmapSource source, out Int32Rect box)
    {
        box = default;
        int sx1 = Math.Clamp((int)Math.Round(source.PixelWidth * StripLeft), 0, source.PixelWidth - 1);
        int sy1 = Math.Clamp((int)Math.Round(source.PixelHeight * StripTop), 0, source.PixelHeight - 1);
        int sx2 = Math.Clamp((int)Math.Round(source.PixelWidth * StripRight), sx1 + 1, source.PixelWidth);
        int sy2 = Math.Clamp((int)Math.Round(source.PixelHeight * StripBottom), sy1 + 1, source.PixelHeight);

        int width = sx2 - sx1;
        int height = sy2 - sy1;
        if (width < 40 || height < 10)
            return false;

        var strip = new CroppedBitmap(source, new Int32Rect(sx1, sy1, width, height));
        var bgra = new FormatConvertedBitmap(strip, PixelFormats.Bgra32, null, 0);
        int stride = width * 4;
        var pixels = new byte[height * stride];
        bgra.CopyPixels(pixels, stride, 0);

        var redCounts = new int[width];
        for (int y = 0; y < height; y++)
        {
            int rowOffset = y * stride;
            for (int x = 0; x < width; x++)
            {
                int i = rowOffset + (x * 4);
                byte b = pixels[i];
                byte g = pixels[i + 1];
                byte r = pixels[i + 2];

                if (r >= 130 && r > g * 1.7 && r > b * 1.7)
                    redCounts[x]++;
            }
        }

        // Scan RIGHT-TO-LEFT from the banner edge to find the red BP icon cluster
        int redRight = -1;
        int redLeft = -1;
        for (int x = width - 1; x >= 0; x--)
        {
            if (redCounts[x] >= 3)
            {
                if (redRight < 0) redRight = x;
                redLeft = x;
            }
            else if (redRight >= 0)
            {
                if (redRight - redLeft >= 4)
                    break;
                redRight = -1;
                redLeft = -1;
            }
        }

        if (redRight < 0 || redRight - redLeft < 4)
            return false;

        // Crop starts 2px to the right of the red BP icon and runs to the banner edge
        int textLeft = Math.Min(width - 12, redRight + 2);
        int textWidth = width - textLeft;
        if (textWidth < 12)
            return false;

        box = new Int32Rect(sx1 + textLeft, sy1, textWidth, height);
        return true;
    }

    private bool DetectResultsHeader(BitmapSource source)
    {
        int hx1 = Math.Clamp((int)Math.Round(source.PixelWidth * HeaderLeft), 0, source.PixelWidth - 1);
        int hy1 = Math.Clamp((int)Math.Round(source.PixelHeight * HeaderTop), 0, source.PixelHeight - 1);
        int hx2 = Math.Clamp((int)Math.Round(source.PixelWidth * HeaderRight), hx1 + 1, source.PixelWidth);
        int hy2 = Math.Clamp((int)Math.Round(source.PixelHeight * HeaderBottom), hy1 + 1, source.PixelHeight);

        var headerCrop = new CroppedBitmap(source, new Int32Rect(hx1, hy1, hx2 - hx1, hy2 - hy1));
        var enlarged = new TransformedBitmap(headerCrop, new ScaleTransform(3.0, 3.0));
        enlarged.Freeze();

        engine.SetVariable("tessedit_char_whitelist", "ABCDEFGHIJKLMNOPQRSTUVWXYZ ");
        using var pix = Pix.LoadFromMemory(EncodePng(enlarged));
        using var page = engine.Process(pix, PageSegMode.SingleBlock);
        var letters = Regex.Replace((page.GetText() ?? string.Empty).ToUpperInvariant(), @"[^A-Z]", "");

        bool hasBloodpoints = letters.Contains("BLOOD") || letters.Contains("POINTS") || letters.Contains("BOOD");
        bool hasEarned = letters.Contains("EARNED") || letters.Contains("EARN") || letters.Contains("MATCH");
        return hasBloodpoints && hasEarned;
    }
    private static int? ParseWalletBalance(string digits)
    {
        if (digits.Length is >= 1 and <= 8 &&
            int.TryParse(digits, out var parsed) &&
            parsed <= 50_000_000)
            return parsed;
        return null;
    }

    private string ReadScoreText(BitmapSource crop, out string bestDigits)
    {
        var gray = new FormatConvertedBitmap(crop, PixelFormats.Gray8, null, 0);
        gray.Freeze();
        var pixels = new byte[gray.PixelWidth * gray.PixelHeight];
        gray.CopyPixels(pixels, gray.PixelWidth, 0);

        var candidateCounts = new Dictionary<string, (int Count, string Raw)>();
        foreach (var threshold in new int[] { 185, 200, 215, 228 })
        {
            var binary = new byte[pixels.Length];
            for (var i = 0; i < pixels.Length; i++)
                binary[i] = pixels[i] >= threshold ? (byte)255 : (byte)0;
            var prepared = BitmapSource.Create(gray.PixelWidth, gray.PixelHeight, 96, 96,
                PixelFormats.Gray8, null, binary, gray.PixelWidth);
            prepared.Freeze();

            foreach (var scale in new double[] { 4.0, 6.0 })
            {
                var enlarged = new TransformedBitmap(prepared, new ScaleTransform(scale, scale));
                enlarged.Freeze();
                foreach (var mode in new[] { PageSegMode.SingleLine, PageSegMode.SingleWord })
                {
                    engine.SetVariable("tessedit_char_whitelist", "0123456789, .");
                    using var pix = Pix.LoadFromMemory(EncodePng(enlarged));
                    using var page = engine.Process(pix, mode);
                    var candidate = (page.GetText() ?? string.Empty).Trim();
                    var candidateDigits = Regex.Replace(candidate, @"[^0-9]", "");

                    if (candidateDigits.Length is < 1 or > 8 ||
                        !int.TryParse(candidateDigits, out var value) ||
                        value > 50_000_000)
                        continue;

                    if (candidateCounts.TryGetValue(candidateDigits, out var existing))
                        candidateCounts[candidateDigits] = (existing.Count + 1, existing.Raw);
                    else
                        candidateCounts[candidateDigits] = (1, candidate);
                }
            }

            var ranked = candidateCounts.Values
                .Select(value => value.Count)
                .OrderByDescending(count => count)
                .ToArray();
            var runnerUp = ranked.Length > 1 ? ranked[1] : 0;
            if (ranked.Length > 0 && ranked[0] >= 4 && ranked[0] - runnerUp >= 2)
                break;
        }

        bestDigits = string.Empty;
        string bestRaw = string.Empty;
        var bestCount = 0;
        var tiedForBest = false;

        foreach (var entry in candidateCounts)
        {
            if (entry.Value.Count > bestCount)
            {
                bestCount = entry.Value.Count;
                bestDigits = entry.Key;
                bestRaw = entry.Value.Raw;
                tiedForBest = false;
            }
            else if (entry.Value.Count == bestCount)
            {
                tiedForBest = true;
            }
        }

        if (bestCount < 3 || tiedForBest)
            bestDigits = string.Empty;

        return bestRaw;
    }

    private static BitmapSource LoadBitmap(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.StreamSource = stream;
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }

    private static byte[] EncodePng(BitmapSource bitmap)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    public void Dispose() => engine.Dispose();
}

public sealed record DbdAnalysis(
    bool PlayerFound,
    string? PlayerName,
    int? Bloodpoints,
    string Outcome,
    BitmapSource? IconCrop,
    string Detail,
    bool IsResultsScreen);
