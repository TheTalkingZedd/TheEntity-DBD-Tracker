namespace TheEntity;

public enum WalletReadingDecision
{
    IgnoreInvalid,
    EstablishBaseline,
    ProcessBalance
}

public static class WalletGainPolicy
{
    // Wallet OCR is the source of truth on every game screen. Results-screen
    // recognition must never be required to process a verified wallet delta.
    public static WalletReadingDecision Evaluate(int? previousWallet, int currentWallet)
    {
        if (currentWallet < 0 || currentWallet > 50_000_000)
            return WalletReadingDecision.IgnoreInvalid;

        if (!previousWallet.HasValue || previousWallet.Value <= 0)
            return currentWallet == 0
                ? WalletReadingDecision.IgnoreInvalid
                : WalletReadingDecision.EstablishBaseline;

        return WalletReadingDecision.ProcessBalance;
    }
}
