using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PT_UD_Desktop_ThuVienSach.Data;
using PT_UD_Desktop_ThuVienSach.Models;

namespace PT_UD_Desktop_ThuVienSach.ViewModels;

public sealed record ColorPreset(string Name, string Hex);

public sealed partial class TopicEditorViewModel : ViewModelBase
{
    private readonly LibraryRepository _repository;
    private readonly Topic? _editingTopic;

    public bool IsEditMode => _editingTopic != null;
    public string DialogTitle => IsEditMode ? "Cập nhật chủ đề sách" : "Thêm chủ đề sách mới";

    public IReadOnlyList<ColorPreset> ColorPresets { get; } =
    [
        new("Xanh dương", "#2563EB"),
        new("Vàng hổ phách", "#D97706"),
        new("Xanh ngọc", "#059669"),
        new("Tím", "#7C3AED"),
        new("Đỏ san hô", "#DC2626"),
        new("Xanh lơ", "#0891B2"),
        new("Hồng", "#DB2777"),
        new("Xám đá", "#475569")
    ];

    [ObservableProperty]
    private string _name = string.Empty;

    [ObservableProperty]
    private string _description = string.Empty;

    [ObservableProperty]
    private string _accentColor = "#2563EB";

    [ObservableProperty]
    private ColorPreset? _selectedColorPreset;

    [ObservableProperty]
    private string? _errorMessage;

    public event Action<bool>? RequestClose;

    public TopicEditorViewModel(LibraryRepository repository, Topic? editingTopic = null)
    {
        _repository = repository;
        _editingTopic = editingTopic;

        if (editingTopic != null)
        {
            Name = editingTopic.Name;
            Description = editingTopic.Description;
            AccentColor = editingTopic.AccentColor;
            SelectedColorPreset = ColorPresets.FirstOrDefault(p =>
                string.Equals(p.Hex, editingTopic.AccentColor, StringComparison.OrdinalIgnoreCase))
                ?? ColorPresets[0];
        }
        else
        {
            SelectedColorPreset = ColorPresets[0];
            AccentColor = SelectedColorPreset.Hex;
        }
    }

    partial void OnSelectedColorPresetChanged(ColorPreset? value)
    {
        if (value != null)
            AccentColor = value.Hex;
    }

    [RelayCommand]
    private void Save()
    {
        ErrorMessage = null;
        try
        {
            if (IsEditMode && _editingTopic != null)
            {
                var updated = new Topic
                {
                    Id = _editingTopic.Id,
                    Name = Name,
                    Description = Description,
                    AccentColor = AccentColor
                };
                _repository.UpdateTopic(updated);
            }
            else
            {
                var created = new Topic
                {
                    Name = Name,
                    Description = Description,
                    AccentColor = AccentColor
                };
                _repository.AddTopic(created);
            }

            RequestClose?.Invoke(true);
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        RequestClose?.Invoke(false);
    }
}
