using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using YMM4_ffMosh.Setting;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Plugin;
using YukkuriMovieMaker.Project;
using YukkuriMovieMaker.Project.Items;
using YukkuriMovieMaker.UndoRedo;

namespace YMM4_ffMosh.ViewModel
{
    internal class DatamoshViewModel : INotifyPropertyChanged, ITimelineToolViewModel
    {
        private Timeline? _timeline;
        private UndoRedoManager? _undoRedoManager;

        private string _statusMessage = "入力動画と出力先を設定して実行ボタンを押してください。";
        public string StatusMessage
        {
            get => _statusMessage;
            set
            {
                _statusMessage = value;
                OnPropertyChanged(nameof(StatusMessage));
            }
        }

        public ICommand ExecuteCommand { get; }

        public DatamoshViewModel()
        {
            ExecuteCommand = new ActionCommand(
                _ => CanExecute(),
                async _ => await ExecuteAsync()
            );

            DatamoshSettings.Default.PropertyChanged += (s, e) =>
            {
                (ExecuteCommand as ActionCommand)?.RaiseCanExecuteChanged();
            };
        }

        private bool CanExecute()
        {
            var settings = DatamoshSettings.Default;
            // 出力先のチェックを消して、入力動画さえあれば実行可能にする！
            return !string.IsNullOrEmpty(settings.InputVideoPath);
        }

        private async Task ExecuteAsync()
        {
            var settings = DatamoshSettings.Default;

            string pluginDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? "";
            string ffgacPath = Path.Combine(pluginDir, "tools", "ffgac.exe");
            string ffeditPath = Path.Combine(pluginDir, "tools", "ffedit.exe");
            string scriptPath = Path.Combine(pluginDir, "tools", "mosh.js");

            if (!File.Exists(ffgacPath) || !File.Exists(ffeditPath))
            {
                MessageBox.Show("toolsフォルダに ffgac.exe または ffedit.exe が見つかりません。", "エラー", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            if (!File.Exists(settings.InputVideoPath))
            {
                MessageBox.Show("入力動画が見つかりません。", "エラー", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            // ==========================================
            // ★追加：出力パスの賢い自動組み立て処理
            // ==========================================
            string outputDir = settings.OutputFolder;
            if (string.IsNullOrWhiteSpace(outputDir))
            {
                // フォルダが空欄なら、入力動画と同じフォルダにする
                outputDir = Path.GetDirectoryName(settings.InputVideoPath) ?? "";
            }

            string outputName = settings.OutputFileName;
            if (string.IsNullOrWhiteSpace(outputName))
            {
                // ファイル名が空欄なら、現在時刻にする (例: ffMosh_20260303_190530.mp4)
                outputName = $"ffMosh_{DateTime.Now:yyyyMMdd_HHmmss}.mp4";
            }
            else if (!outputName.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase))
            {
                // ユーザーが拡張子を書き忘れていたら優しく付けてあげる
                outputName += ".mp4";
            }

            // 完成した最終的な出力フルパス
            string finalOutputPath = Path.Combine(outputDir, outputName);
            // ==========================================

            string tempDir = Path.GetTempPath();
            string tempAvi1 = Path.Combine(tempDir, "ffMosh_step1.avi");
            string tempAvi2 = Path.Combine(tempDir, "ffMosh_step2.avi");
            string tempScript = Path.Combine(tempDir, "temp_mosh.js");

            // ★追加：Swap用の一時ファイル
            string tempDonorAvi = Path.Combine(tempDir, "ffMosh_donor.avi");
            string tempDonorJson = Path.Combine(tempDir, "ffMosh_donor.json");
            string tempDonorJs = Path.Combine(tempDir, "temp_donor.js");

            int calculatedLength = 300;

            try
            {
                // ==========================================
                // ★追加：JSエラー回避のため、常に空のダミーJSを作っておく
                // ==========================================
                File.WriteAllText(tempDonorJs, "export const donor_data =[];");

                // ==========================================
                // STEP 1: MP4 -> モッシュ用AVI
                // ==========================================
                StatusMessage = "Step 1/3: 動画をモッシュ用形式に変換中...";
                string keyframeArgs = settings.IsRemoveIFrames ? "-g 1000 -sc_threshold 0" : "";
                string args1 = $"-y -v warning -i \"{settings.InputVideoPath}\" -an -c:v mpeg4 -vtag xvid -qscale:v 2 {keyframeArgs} \"{tempAvi1}\"";
                var result1 = await RunCommandAsync(ffgacPath, args1, true);
                if (!result1.Success) return;

                calculatedLength = CalculateFrameLengthFromLog(result1.Log);

                // ==========================================
                // ★追加：STEP 1.5: Swapモードなら、別動画の動きを抽出する！
                // ==========================================
                if (settings.MoshMode == MoshMode.Swap)
                {
                    if (string.IsNullOrEmpty(settings.SwapVideoPath) || !File.Exists(settings.SwapVideoPath))
                    {
                        MessageBox.Show("Swapモードを使用するには、Swap元動画を指定してください。", "エラー", MessageBoxButton.OK, MessageBoxImage.Error);
                        return;
                    }

                    // Swap元の動画も、入力動画と同じ条件でAVIにする
                    string argsDonor1 = $"-y -v warning -i \"{settings.SwapVideoPath}\" -an -c:v mpeg4 -vtag xvid -qscale:v 2 {keyframeArgs} \"{tempDonorAvi}\"";
                    var resultDonor1 = await RunCommandAsync(ffgacPath, argsDonor1, false);
                    if (!resultDonor1.Success) return;

                    // ffedit の -e オプションを使って、動き(JSON)を抽出する！
                    string argsDonor2 = $"-i \"{tempDonorAvi}\" -f mv -e \"{tempDonorJson}\"";
                    var resultDonor2 = await RunCommandAsync(ffeditPath, argsDonor2, false);
                    if (!resultDonor2.Success) return;

                    // 抽出した巨大なJSONを読み込み、「export const donor_data = {...}」で囲ってJSファイル化する
                    string json = File.ReadAllText(tempDonorJson);
                    File.WriteAllText(tempDonorJs, $"export const donor_data = {json};");
                }

                // ==========================================
                // ★JSのテンプレートに変数を流し込む
                // ==========================================
                string templatePath = Path.Combine(pluginDir, "tools", "mosh_template.js");
                if (File.Exists(templatePath))
                {
                    string jsCode = File.ReadAllText(templatePath);
                    jsCode = jsCode.Replace("__INTENSITY__", settings.Intensity.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    jsCode = jsCode.Replace("__SMEAR__", settings.SmearProbability.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    jsCode = jsCode.Replace("__THRESHOLD__", settings.Threshold.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    jsCode = jsCode.Replace("__BLEND__", settings.Blend.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    jsCode = jsCode.Replace("__ACCEL__", settings.Acceleration.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    jsCode = jsCode.Replace("__HOLD__", settings.IsHoldFrames ? "true" : "false");
                    jsCode = jsCode.Replace("__MODE__", settings.MoshMode.ToString());

                    // ★追加：JSが「temp_donor.js」を確実にimportできるように、パスの「\」を「/」に直して埋め込む
                    string safeDonorPath = tempDonorJs.Replace("\\", "/");
                    jsCode = jsCode.Replace("__DONOR_JS_PATH__", safeDonorPath);

                    File.WriteAllText(tempScript, jsCode);
                }
                else
                {
                    MessageBox.Show("mosh_template.js が見つかりません。", "エラー");
                    return;
                }

                // ==========================================
                // STEP 2: ffedit でデータモッシュ実行
                // ==========================================
                StatusMessage = "Step 2/3: mosh.js を使ってデータモッシュ処理中...";
                // ★ -s で読み込ませるファイルを tempScript に変更！
                string args2 = $"-i \"{tempAvi1}\" -f mv -s \"{tempScript}\" -o \"{tempAvi2}\"";
                var result2 = await RunCommandAsync(ffeditPath, args2, false);
                if (!result2.Success) return;

                // ==========================================
                // STEP 3: AVI -> 最終出力MP4 に変換
                // ==========================================
                StatusMessage = "Step 3/3: YMM4用のMP4に再変換中...";
                string args3 = $"-y -v warning -i \"{tempAvi2}\" -c:v mpeg4 -qscale:v 2 -pix_fmt yuv420p \"{finalOutputPath}\"";
                var result3 = await RunCommandAsync(ffgacPath, args3, false);
                if (!result3.Success) return;

                // ==========================================
                // 完了とタイムラインへの自動追加 (tenContΔさん方式 + 長さ自動設定)
                // ==========================================
                StatusMessage = "処理が完了しました。タイムラインに追加しています...";

                bool addedToTimeline = false;
                if (_timeline != null && _undoRedoManager != null)
                {
                    try
                    {
                        var videoItem = new VideoItem();
                        videoItem.FilePath = finalOutputPath; // ★ここも差し替え

                        // ★ここで計算した正確なフレーム数を設定！
                        videoItem.Length = calculatedLength;

                        int targetFrame = _timeline.CurrentFrame;
                        int targetLayer = 0;

                        // 確実な追加処理
                        Type type = _timeline.GetType();
                        var tryAddItemsMethod = type.GetMethod("TryAddItems", BindingFlags.Public | BindingFlags.Instance);

                        if (tryAddItemsMethod != null)
                        {
                            // 引数を安全に組み立てる
                            IItem[] itemsArray = new IItem[] { videoItem };
                            object[] invokeArgs = new object[] { itemsArray, targetFrame, targetLayer, true };

                            var parameters = tryAddItemsMethod.GetParameters();
                            if (parameters.Length == 4)
                            {
                                tryAddItemsMethod.Invoke(_timeline, invokeArgs);
                                addedToTimeline = true;
                            }
                            else if (parameters.Length == 3)
                            {
                                // 引数が3つのバージョンのYMM4対策
                                object[] invokeArgs3 = new object[] { itemsArray, targetFrame, targetLayer };
                                tryAddItemsMethod.Invoke(_timeline, invokeArgs3);
                                addedToTimeline = true;
                            }
                        }

                        if (addedToTimeline)
                        {
                            _undoRedoManager.Record();
                        }
                    }
                    catch (Exception ex)
                    {
                        addedToTimeline = false;
                        Debug.WriteLine($"タイムライン追加失敗: {ex.Message}");
                    }
                }

                if (addedToTimeline)
                {
                    StatusMessage = "成功！モッシュ動画をタイムラインに追加しました。";
                }
                else
                {
                    StatusMessage = "処理完了。出力ファイルをタイムラインにドラッグ＆ドロップしてください。";
                    MessageBox.Show("処理が完了しました。\n出力ファイルをタイムラインに手動で配置してください。", "完了", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                StatusMessage = $"予期せぬエラーが発生しました: {ex.Message}";
                MessageBox.Show(StatusMessage, "エラー", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                // お掃除
                if (File.Exists(tempAvi1)) File.Delete(tempAvi1);
                if (File.Exists(tempAvi2)) File.Delete(tempAvi2);
            }
        }

        // --- ログから秒数とfpsを抽出してフレーム数を計算する処理 ---
        private int CalculateFrameLengthFromLog(string log)
        {
            try
            {
                double totalSeconds = 0;
                double fps = 60.0; // 見つからなかった場合のデフォルト

                // Duration: 00:00:05.00 のような文字列を探す
                var durMatch = Regex.Match(log, @"Duration:\s*(\d{2}):(\d{2}):(\d{2}\.\d{2})");
                if (durMatch.Success)
                {
                    int h = int.Parse(durMatch.Groups[1].Value);
                    int m = int.Parse(durMatch.Groups[2].Value);
                    double s = double.Parse(durMatch.Groups[3].Value);
                    totalSeconds = (h * 3600) + (m * 60) + s;
                }

                // 60 fps のような文字列を探す
                var fpsMatch = Regex.Match(log, @"(\d+(?:\.\d+)?)\s*fps");
                if (fpsMatch.Success)
                {
                    fps = double.Parse(fpsMatch.Groups[1].Value);
                }

                int frames = (int)Math.Ceiling(totalSeconds * fps);
                return frames > 0 ? frames : 300;
            }
            catch
            {
                return 300; // パースに失敗した場合はとりあえず300フレーム
            }
        }

        // --- 外部プロセスの実行用メソッド（ログを返すように改良） ---
        private async Task<(bool Success, string Log)> RunCommandAsync(string exePath, string args, bool returnLog)
        {
            using var process = new Process();
            process.StartInfo.FileName = exePath;
            process.StartInfo.Arguments = args;
            process.StartInfo.UseShellExecute = false;
            process.StartInfo.CreateNoWindow = true;
            process.StartInfo.RedirectStandardError = true;
            process.StartInfo.RedirectStandardOutput = true;

            // ログを取得するために ffprobe モードに近い情報を出させる（-v warning を一時的に外す）
            if (returnLog)
            {
                process.StartInfo.Arguments = args.Replace("-v warning", "");
            }

            process.Start();

            var errorTask = process.StandardError.ReadToEndAsync();
            var outputTask = process.StandardOutput.ReadToEndAsync();

            await process.WaitForExitAsync();

            string error = await errorTask;
            string output = await outputTask;
            string combinedLog = error + "\n" + output;

            if (process.ExitCode != 0)
            {
                MessageBox.Show($"実行に失敗しました。\n\n[ツール]\n{Path.GetFileName(exePath)}\n\n[エラー詳細]\n{combinedLog}", "エラー", MessageBoxButton.OK, MessageBoxImage.Error);
                return (false, combinedLog);
            }
            return (true, combinedLog);
        }

        public void SetTimelineToolInfo(TimelineToolInfo info)
        {
            _timeline = info.Timeline;
            _undoRedoManager = info.UndoRedoManager;
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}