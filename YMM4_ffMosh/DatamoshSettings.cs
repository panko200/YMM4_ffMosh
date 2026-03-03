using System.ComponentModel.DataAnnotations;
using YukkuriMovieMaker.Plugin;

namespace YMM4_ffMosh.Setting
{
    public enum MoshMode
    {
        [Display(Name = "Multiply (増幅・崩壊)", Description = "元の動きを激しく増幅します")] Multiply, [Display(Name = "Melt (ドロドロ溶解)", Description = "下方向に強制的に溶かします")] Melt, [Display(Name = "Wind (右方向に流す)", Description = "右方向にピクセルを流します")] Wind, [Display(Name = "Bloom (自己増殖)", Description = "Pフレームの複製のように動きを焼き付けます")] Bloom, [Display(Name = "Explode (爆発)", Description = "ピクセルを四方八方に吹き飛ばします")] Explode, [Display(Name = "Zoom In (拡大)", Description = "画面の中心から外側へピクセルが拡散します")] Zoom, [Display(Name = "Zoom Out (縮小)", Description = "画面の外側から中心へピクセルが収束します")] ZoomOut, [Display(Name = "Wave H (横波)", Description = "サイン波を使って画面を横に波立たせます")] Wave,[Display(Name = "Wave V (縦波)", Description = "サイン波を使って画面を縦に波立たせます")] WaveV, [Display(Name = "Spatial (空間反転)", Description = "画面の左右で動きの方向を反転させます")] Spatial,[Display(Name = "Swap (動きの移植)", Description = "別の動画(Donor)の動きを移植します")] Swap
    }

    internal class DatamoshSettings : SettingsBase<DatamoshSettings>
    {
        public override SettingsCategory Category => SettingsCategory.None;
        public override string Name => "YMM4_ffMosh設定";
        public override bool HasSettingView => true;
        public override object? SettingView => new DatamoshSettingsView();

        private string inputVideoPath = "";
        public string InputVideoPath { get => inputVideoPath; set => Set(ref inputVideoPath, value); }

        private string outputFolder = "";
        public string OutputFolder { get => outputFolder; set => Set(ref outputFolder, value); }

        private string outputFileName = "";
        public string OutputFileName { get => outputFileName; set => Set(ref outputFileName, value); }

        // ★追加：Swap(移植)元の動画パス
        private string swapVideoPath = "";
        public string SwapVideoPath { get => swapVideoPath; set => Set(ref swapVideoPath, value); }

        private MoshMode moshMode = MoshMode.Multiply;
        public MoshMode MoshMode { get => moshMode; set => Set(ref moshMode, value); }

        private bool isRemoveIFrames = true;
        public bool IsRemoveIFrames { get => isRemoveIFrames; set => Set(ref isRemoveIFrames, value); }

        private bool isHoldFrames = false;
        public bool IsHoldFrames { get => isHoldFrames; set => Set(ref isHoldFrames, value); }

        private double threshold = 0.0;
        public double Threshold { get => threshold; set => Set(ref threshold, value); }

        private double intensity = 2.0;
        public double Intensity { get => intensity; set => Set(ref intensity, value); }

        private double acceleration = 0.0;
        public double Acceleration { get => acceleration; set => Set(ref acceleration, value); }

        private double smearProbability = 0.0;
        public double SmearProbability { get => smearProbability; set => Set(ref smearProbability, value); }

        private double blend = 100.0;
        public double Blend { get => blend; set => Set(ref blend, value); }

        public override void Initialize() { }
    }
}