using YMM4_ffMosh.View;
using YMM4_ffMosh.ViewModel;
using YukkuriMovieMaker.Plugin;
using System;

namespace YMM4_ffMosh
{
    public class DatamoshPlugin : IToolPlugin
    {
        public string Name => "YMM4_ffMosh";
        public Type ViewModelType => typeof(DatamoshViewModel);
        public Type ViewType => typeof(DatamoshControl);
    }
}