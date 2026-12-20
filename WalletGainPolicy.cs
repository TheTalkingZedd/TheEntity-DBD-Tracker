namespace TheEntity;

public enum WalletReadingDecision
{
    IgnoreInvalid,
    EstablishBaseline,
    HoldForResultsScreen,
    HoldForTrustedLobbyBaseline,
    ProcessBalance
}

public static class WalletGainPolicy
{
    public static WalletReadingDecision Evaluate(int? previousWallet, int currentWallet, bool isResultsScreen)
    {
        if (currentWallet < 0 || currentWallet > 50_000_000)
            return WalletReadingDecision.IgnoreInvalid;

        if (!previousWallet.HasValue)
        {
            if (isResultsScreen || currentWallet == 0)
                return WalletReadingDecision.HoldForTrustedLobbyBaseline;

            return WalletReadingDecision.EstablishBaseline;
        }

        if (currentWallet > previousWallet.Value && !isResultsScreen)
            return WalletReadingDecision.HoldForResultsScreen;

        return WalletReadingDecision.ProcessBalance;
    }
}
