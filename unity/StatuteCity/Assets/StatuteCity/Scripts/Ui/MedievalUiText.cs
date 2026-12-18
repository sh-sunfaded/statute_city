using System;
using StatuteCity.Core;
using StatuteCity.Slm;

namespace StatuteCity.Game.Ui
{
    /// <summary>Small UI-side label helpers shared by the medieval desk panels. Only UI labels are translated (D10).</summary>
    public static class MedievalUiText
    {
        private static readonly string[] AxisFallbacks =
        {
            "財政", "信用と貸付", "土地利用と地価", "建築と防災", "交通と土木", "治安", "水と衛生・医療", "公害と環境",
            "人口と住宅", "商業と産業", "文化と宗教・教育", "外交と通商", "ギルドと労働", "救貧と相互扶助", "食料と資源・動力", "技術と建築術",
        };

        public static string AxisName(int axis)
        {
            string key = "medieval.axis." + axis.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (UiStrings.Has(key)) return UiStrings.T(key);
            return axis >= 0 && axis < AxisFallbacks.Length ? AxisFallbacks[axis] : "";
        }

        public static string Loc(string key, string fallback)
        {
            return UiStrings.Has(key) ? UiStrings.T(key) : fallback;
        }

        public static string FormatCount(string key, string fallback, params object[] args)
        {
            string template = Loc(key, fallback);
            return args != null && args.Length > 0 ? string.Format(System.Globalization.CultureInfo.InvariantCulture, template, args) : template;
        }
    }
}
