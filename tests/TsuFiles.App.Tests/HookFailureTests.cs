using SharpHook;
using SharpHook.Data;
using TsuFiles.App.Services.Triggers;
using TsuFiles.App.ViewModels.Pages;

namespace TsuFiles.App.Tests;

public class HookFailureTests
{
    [Fact]
    public void A_Linux_back_end_that_does_not_load_is_recognised()
    {
        Assert.True(TriggerService.IsMissingLinuxBackend(new HookException(UioHookResult.ErrorLinuxLoadBackend)));
        Assert.False(TriggerService.IsMissingLinuxBackend(new HookException(UioHookResult.ErrorAxApiDisabled)));
        Assert.False(TriggerService.IsMissingLinuxBackend(new InvalidOperationException("ErrorLinuxLoadBackend")));
    }
}
