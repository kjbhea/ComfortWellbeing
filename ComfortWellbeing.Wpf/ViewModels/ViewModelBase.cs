using CommunityToolkit.Mvvm.ComponentModel;
using ComfortWellbeing.Desktop.Services;

namespace ComfortWellbeing.Desktop.ViewModels;

public abstract partial class ViewModelBase : ObservableObject
{
    [ObservableProperty]
    private bool _isBusy;

    /// <summary>DB 작업 공통 처리: 진행 표시 + 예외 메시지</summary>
    protected async Task<bool> RunAsync(Func<Task> action)
    {
        IsBusy = true;
        try
        {
            await action();
            return true;
        }
        catch (Exception ex)
        {
            await Dialog.ErrorAsync(ex.Message);
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
