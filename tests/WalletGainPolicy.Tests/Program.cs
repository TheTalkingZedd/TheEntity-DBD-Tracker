using TheEntity;

var cases = new (string Name, int? Previous, int Current, WalletReadingDecision Expected)[]
{
    ("first stable wallet reading establishes baseline without earnings", null, 627_625, WalletReadingDecision.EstablishBaseline),
    ("zero saved baseline is replaced by first positive wallet reading", 0, 627_625, WalletReadingDecision.EstablishBaseline),
    ("zero cannot establish a baseline", null, 0, WalletReadingDecision.IgnoreInvalid),
    ("30k gain is processed without results-screen detection", 627_625, 657_625, WalletReadingDecision.ProcessBalance),
    ("large legitimate gain is not capped", 627_625, 2_627_625, WalletReadingDecision.ProcessBalance),
    ("gain after missed results screen is processed from wallet delta", 440_460, 534_046, WalletReadingDecision.ProcessBalance),
    ("next gain after brief lobby is processed from wallet delta", 534_046, 627_632, WalletReadingDecision.ProcessBalance),
    ("wallet decrease from spending updates baseline", 627_625, 500_000, WalletReadingDecision.ProcessBalance),
    ("unchanged wallet is a valid no-op", 627_625, 627_625, WalletReadingDecision.ProcessBalance),
    ("negative OCR is rejected", 627_625, -1, WalletReadingDecision.IgnoreInvalid),
    ("out-of-range OCR is rejected", 627_625, 50_000_001, WalletReadingDecision.IgnoreInvalid)
};

var failures = 0;
foreach (var test in cases)
{
    var actual = WalletGainPolicy.Evaluate(test.Previous, test.Current);
    if (actual != test.Expected)
    {
        Console.Error.WriteLine($"FAIL: {test.Name}. Expected {test.Expected}, got {actual}.");
        failures++;
    }
    else
    {
        Console.WriteLine($"PASS: {test.Name}");
    }
}

Console.WriteLine($"Wallet policy tests: {cases.Length - failures}/{cases.Length} passed.");
return failures == 0 ? 0 : 1;
