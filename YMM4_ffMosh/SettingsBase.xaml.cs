using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace YMM4_ffMosh.Setting
{
    public partial class SettingsBase : UserControl
    {
        public SettingsBase()
        {
            InitializeComponent();
        }

        // 入力動画の参照ボタン
        private void SelectInput_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog { Filter = "動画ファイル (*.mp4;*.avi;*.mov)|*.mp4;*.avi;*.mov|すべてのファイル (*.*)|*.*" };
            if (dialog.ShowDialog() == true)
            {
                DatamoshSettings.Default.InputVideoPath = dialog.FileName;
            }
        }

        // 出力動画の参照ボタン
        private void SelectOutputFolder_Click(object sender, RoutedEventArgs e)
        {
            // .NET 8以降で使えるモダンなフォルダ選択ダイアログ
            var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "出力先フォルダを選択" };
            if (dialog.ShowDialog() == true)
            {
                DatamoshSettings.Default.OutputFolder = dialog.FolderName;
            }
        }
        // ★追加：Swap元の参照ボタン
        private void SelectSwap_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "動画ファイル (*.mp4;*.avi;*.mov)|*.mp4;*.avi;*.mov|すべてのファイル (*.*)|*.*" };
            if (dialog.ShowDialog() == true)
            {
                DatamoshSettings.Default.SwapVideoPath = dialog.FileName;
            }
        }
    }
}