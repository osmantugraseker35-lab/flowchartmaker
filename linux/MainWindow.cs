using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Media;

namespace Akis;

// The Linux window around the editor: its title, its size, and the question before closing with unsaved changes.
class MainWindow : Window {
    public readonly Editor Editor;
    public BoardView Board => Editor.Board;
    public Task Edit() => Editor.Edit();
    bool allowClose;

    public MainWindow(string initial = null) {
        Width = 1240; Height = 790; MinWidth = 900; MinHeight = 600; Background = Brushes.White;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Editor = new Editor(initial) { Exit = Close };
        Title = Editor.WindowTitle;
        Editor.TitleChanged += t => Title = t;
        Content = Editor;
        Closing += async (_, e) => {
            if (allowClose || !Editor.Dirty) return;
            e.Cancel = true;
            if (await Editor.Confirm()) { allowClose = true; Close(); }
        };
    }
}
