using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using PT_UD_Desktop_ThuVienSach.Data;
using PT_UD_Desktop_ThuVienSach.Views;

namespace PT_UD_Desktop_ThuVienSach;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var database = new LibraryDatabase();
            database.Initialize(seedSampleData: true);
            var repository = new LibraryRepository(database);

            desktop.MainWindow = new MainWindow(repository);
        }

        base.OnFrameworkInitializationCompleted();
    }
}
