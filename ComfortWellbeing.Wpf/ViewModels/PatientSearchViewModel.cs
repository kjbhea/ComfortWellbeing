using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ComfortWellbeing.Desktop.Data;
using ComfortWellbeing.Desktop.Models;
using ComfortWellbeing.Desktop.Services;

namespace ComfortWellbeing.Desktop.ViewModels;

/// <summary>환자 검색 팝업: 환자번호 / 이름 / 생년월일 / 전화번호로 찾아 선택</summary>
public partial class PatientSearchViewModel : ViewModelBase
{
    private readonly PatientRepository _repo = new();

    public PatientSearchViewModel(string keyword, IEnumerable<PatientOption>? results)
    {
        _keyword = keyword;
        if (results is null) return;
        foreach (var r in results) Results.Add(r);
        SelectedResult = Results.FirstOrDefault();
        UpdateCount();
    }

    public ObservableCollection<PatientOption> Results { get; } = new();

    [ObservableProperty] private string _keyword;
    [ObservableProperty] private PatientOption? _selectedResult;
    [ObservableProperty] private string _countText = "환자번호, 이름, 생년월일, 전화번호로 검색하세요";

    /// <summary>검색이 끝나 결과 목록으로 포커스를 옮길 때 (결과 있음)</summary>
    public event Action? Searched;

    [RelayCommand]
    private async Task SearchAsync()
    {
        if (string.IsNullOrWhiteSpace(Keyword))
        {
            await Dialog.InfoAsync("환자번호, 이름, 생년월일 또는 전화번호를 입력하세요.");
            return;
        }

        List<PatientOption> found = new();
        if (!await RunAsync(async () => found = await _repo.SearchAsync(Keyword))) return;

        Results.Clear();
        foreach (var r in found) Results.Add(r);
        SelectedResult = Results.FirstOrDefault();
        UpdateCount();

        if (Results.Count == 0) await Dialog.InfoAsync($"'{Keyword.Trim()}' 에 해당하는 환자가 없습니다.");
        else Searched?.Invoke();
    }

    private void UpdateCount()
        => CountText = Results.Count >= PatientRepository.SearchLimit
            ? $"검색결과 {Results.Count:N0}명 (최대 {PatientRepository.SearchLimit}명까지 표시 · 검색어를 더 자세히 입력하세요)"
            : $"검색결과 {Results.Count:N0}명";
}
