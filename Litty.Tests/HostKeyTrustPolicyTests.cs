using Litty.Core.Services;

namespace Litty.Tests;

public class HostKeyTrustPolicyTests
{
    [Fact]
    public void Trusted_always_allows_without_persist()
    {
        var action = HostKeyTrustPolicy.Resolve(HostKeyDecision.Trusted, HostKeyPromptResult.Reject);
        Assert.True(action.CanTrust);
        Assert.False(action.Persist);
    }

    [Theory]
    [InlineData(HostKeyPromptResult.AcceptAndSave, true, true)]
    [InlineData(HostKeyPromptResult.AcceptOnce, true, false)]
    [InlineData(HostKeyPromptResult.Reject, false, false)]
    public void Unknown_and_mismatch_honor_prompt(
        HostKeyPromptResult prompt,
        bool canTrust,
        bool persist)
    {
        foreach (var decision in new[] { HostKeyDecision.Unknown, HostKeyDecision.Mismatch })
        {
            var action = HostKeyTrustPolicy.Resolve(decision, prompt);
            Assert.Equal(canTrust, action.CanTrust);
            Assert.Equal(persist, action.Persist);
        }
    }

    [Fact]
    public void Default_prompt_saves_unknown_rejects_mismatch()
    {
        Assert.Equal(HostKeyPromptResult.AcceptAndSave, HostKeyTrustPolicy.DefaultPrompt(HostKeyDecision.Unknown));
        Assert.Equal(HostKeyPromptResult.Reject, HostKeyTrustPolicy.DefaultPrompt(HostKeyDecision.Mismatch));
    }
}
