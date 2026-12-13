using Broomstick.App.ViewModels;
using Wpf.Ui.Controls;
using WinMessageBox = System.Windows.MessageBox;
using WinMessageBoxButton = System.Windows.MessageBoxButton;
using WinMessageBoxImage = System.Windows.MessageBoxImage;
using WinMessageBoxResult = System.Windows.MessageBoxResult;

namespace Broomstick.App;

public partial class MainWindow : FluentWindow
{
    public MainWindow()
    {
        InitializeComponent();

        if (DataContext is MainViewModel vm)
        {
            vm.Startup.RefreshCommand.Execute(null);
            vm.Duplicates.Confirm = message =>
                WinMessageBox.Show(this, message, "Remover duplicados",
                    WinMessageBoxButton.YesNo, WinMessageBoxImage.Warning) == WinMessageBoxResult.Yes;
            vm.Duplicates.PickFolder = () => PickFolder("Pasta para procurar duplicados");
            vm.DiskMap.PickFolder = () => PickFolder("Pasta para analisar");
            vm.Updates.Confirm = message =>
                WinMessageBox.Show(this, message, "Atualizar programas",
                    WinMessageBoxButton.YesNo, WinMessageBoxImage.Question) == WinMessageBoxResult.Yes;
            vm.Cleanup.Confirm = message =>
                WinMessageBox.Show(this, message, "Confirmar limpeza",
                    WinMessageBoxButton.YesNo, WinMessageBoxImage.Warning) == WinMessageBoxResult.Yes;
            vm.Cleanup.PickSaveFile = PickSaveFile;
        }
    }

    private string? PickSaveFile(string suggestedName)
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Salvar relatório da limpeza",
            FileName = suggestedName,
            DefaultExt = ".txt",
            Filter = "Arquivo de texto (*.txt)|*.txt",
        };
        return dialog.ShowDialog(this) == true ? dialog.FileName : null;
    }

    private string? PickFolder(string title)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = title };
        return dialog.ShowDialog(this) == true ? dialog.FolderName : null;
    }
}
