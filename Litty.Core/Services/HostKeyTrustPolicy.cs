namespace Litty.Core.Services;

public readonly record struct HostKeyTrustAction(bool CanTrust, bool Persist);

public static class HostKeyTrustPolicy
{
    /// <summary>
    /// Decides whether an SSH host key prompt result should allow the connection
    /// and whether the fingerprint should be saved.
    /// </summary>
    public static HostKeyTrustAction Resolve(HostKeyDecision decision, HostKeyPromptResult prompt)
    {
        if (decision == HostKeyDecision.Trusted)
            return new HostKeyTrustAction(CanTrust: true, Persist: false);

        var canTrust = prompt is HostKeyPromptResult.AcceptOnce or HostKeyPromptResult.AcceptAndSave;
        var persist = prompt == HostKeyPromptResult.AcceptAndSave;
        return new HostKeyTrustAction(canTrust, persist);
    }

    /// <summary>Default prompt when the UI cannot ask: unknown hosts are saved; mismatches are rejected.</summary>
    public static HostKeyPromptResult DefaultPrompt(HostKeyDecision decision) =>
        decision == HostKeyDecision.Mismatch
            ? HostKeyPromptResult.Reject
            : HostKeyPromptResult.AcceptAndSave;
}
