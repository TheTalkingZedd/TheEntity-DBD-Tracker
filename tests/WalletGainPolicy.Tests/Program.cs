using TheEntity;

var cases = new (string Name, int? Previous, int Current, bool Results, WalletReadingDecision Expected)[]
{
    ("first lobby wallet establishes baseline without earnings", null, 627_625, false, WalletReadingDecision.EstablishBaseline),
    ("missing baseline on results screen is held", null, 627_625, true, WalletReadingDecision.HoldForTrustedLobbyBaseline),
    ("zero saved baseline on results screen is held", 0, 627_625, true, WalletReadingDecision.HoldForTrustedLobbyBaseline),
    ("zero saved baseline can only be replaced by lobby reading", 0, 627_625, false, WalletReadingDecision.EstablishBaseline),
    ("zero cannot establish an untrusted baseline", null, 0, false, WalletReadingDecision.HoldForTrustedLobbyBaseline),
    ("30k gain on results screen is processed", 627_625, 657_625, true, WalletReadingDecision.ProcessBalance),
    ("large legitimate gain is not capped", 627_625, 2_627_625, true, WalletReadingDecision.ProcessBalance),
    ("increase outside results screen is held", 627_625, 657_625, false, WalletReadingDecision.HoldForResultsScreen),
    ("spending is processed as a baseline decrease", 627_625, 500_000, false, WalletReadingDecision.ProcessBalance),
    ("unchanged wallet is processed as no-op", 627_625, 627_625, false, WalletReadingDecision.ProcessBalance),
    ("negative OCR is rejected", 627_625, -1, true, WalletReadingDecision.IgnoreInvalid),
    ("out-of-range OCR is rejected", 627_625, 50_000_001, true, WalletReadingDecision.IgnoreInvalid)
};

var failures = 0;
foreach (var test in cases)
{
    var actual = WalletGainPolicy.Evaluate(test.Previous, test.Current, test.Results);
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
