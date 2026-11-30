using Beacon.Core.Services;

namespace Beacon.Core.Tests;

/// <summary>BEACON-OAUTH-001：GitHub Device Flow 轮询状态机全分支。</summary>
public class DeviceFlowStateMachineTests
{
    [Fact]
    public void Parse_PendingError_ReturnsPending()
    {
        Assert.Equal(DeviceFlowState.Pending, DeviceFlowStateMachine.Parse(false, "authorization_pending", false));
    }

    [Fact]
    public void Parse_SlowDown_ReturnsSlowDown()
    {
        Assert.Equal(DeviceFlowState.SlowDown, DeviceFlowStateMachine.Parse(false, "slow_down", false));
    }

    [Fact]
    public void Parse_Denied_ReturnsDenied()
    {
        Assert.Equal(DeviceFlowState.Denied, DeviceFlowStateMachine.Parse(false, "access_denied", false));
    }

    [Fact]
    public void Parse_Expired_ReturnsExpired()
    {
        Assert.Equal(DeviceFlowState.Expired, DeviceFlowStateMachine.Parse(false, "expired_token", false));
    }

    [Fact]
    public void Parse_SuccessWithToken_ReturnsSucceeded()
    {
        Assert.Equal(DeviceFlowState.Succeeded, DeviceFlowStateMachine.Parse(true, null, true));
    }

    [Fact]
    public void Parse_UnknownError_ReturnsFailed()
    {
        Assert.Equal(DeviceFlowState.Failed, DeviceFlowStateMachine.Parse(false, "unsupported_grant_type", false));
    }

    [Fact]
    public void Parse_SuccessWithoutToken_ReturnsFailed()
    {
        Assert.Equal(DeviceFlowState.Failed, DeviceFlowStateMachine.Parse(true, null, false));
    }

    [Fact]
    public void NextInterval_SlowDown_AddsFiveSeconds()
    {
        Assert.Equal(10, DeviceFlowStateMachine.NextInterval(5, DeviceFlowState.SlowDown));
    }

    [Fact]
    public void NextInterval_OtherStates_KeepsInterval()
    {
        Assert.Equal(5, DeviceFlowStateMachine.NextInterval(5, DeviceFlowState.Pending));
        Assert.Equal(5, DeviceFlowStateMachine.NextInterval(5, DeviceFlowState.Succeeded));
    }
}
