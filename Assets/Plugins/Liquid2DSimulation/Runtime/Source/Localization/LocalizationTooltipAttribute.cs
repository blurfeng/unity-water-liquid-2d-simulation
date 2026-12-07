using System;
using UnityEngine;

namespace Fs.Liquid2D.Localization
{
    /// <summary>
    /// 本地化工具提示特性，支持中、英、日三种语言的工具提示。
    /// 按 <see cref="LanguageOverride"/>（编辑器的语言设置）选择语言，未设置时跟随系统语言。
    /// Localization tooltip attribute that supports Chinese, English, and Japanese tooltips.
    /// Picks the language by <see cref="LanguageOverride"/> (the editor language setting), or the system language when unset.
    /// ローカル化ツールチップ属性は、中国語、英語、日本語のツールチップをサポートしています。
    /// <see cref="LanguageOverride"/>（エディタの言語設定）で言語を選び、未設定ならシステム言語に従います。
    /// </summary>
    [AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = true)]
    public class LocalizationTooltipAttribute : TooltipAttribute
    {
        public string Chinese { get; private set; }
        public string English { get; private set; }
        public string Japanese { get; private set; }

        /// <summary>
        /// 语言覆盖：<see cref="SystemLanguage.Unknown"/>（默认）表示跟随系统语言，否则固定为中文 / 英文 / 日文。
        /// 由编辑器按 Liquid2D 的语言设置在加载时写入；本特性在构造时取文本，改动后需重新加载脚本域才会体现在 tooltip 上。
        /// Language override: <see cref="SystemLanguage.Unknown"/> (default) follows the system language; otherwise
        /// Chinese / English / Japanese. Written by the editor on load from the Liquid2D language setting. This attribute
        /// picks its text when constructed, so tooltips reflect a change only after a script reload.
        /// 言語の上書き：<see cref="SystemLanguage.Unknown"/>（既定）はシステム言語に従い、それ以外は中国語 / 英語 / 日本語に固定します。
        /// エディタが Liquid2D の言語設定から読み込み時に書き込みます。本属性は構築時に文言を選ぶため、ツールチップへの反映はスクリプト再読み込み後です。
        /// </summary>
        public static SystemLanguage LanguageOverride { get; set; } = SystemLanguage.Unknown;

        public LocalizationTooltipAttribute(string chinese, string english = "", string japanese = "")
            : base(Localize(chinese, english, japanese))
        {
            Chinese = chinese ?? "";
            English = english ?? "";
            Japanese = japanese ?? "";
        }

        /// <summary>
        /// 按当前语言（<see cref="LanguageOverride"/>，未设置时为系统语言）选择文本；该语言为空时按英→中→日回退。
        /// Picks the text for the current language (<see cref="LanguageOverride"/>, or the system language when unset);
        /// falls back en→zh→ja when that language's text is empty.
        /// 現在の言語（<see cref="LanguageOverride"/>、未設定ならシステム言語）の文言を選びます。空の場合は英→中→日で回退します。
        /// </summary>
        public static string Localize(string chinese, string english, string japanese)
        {
            // ⚠ Application.systemLanguage 不能在序列化/加载线程调用：例如 [FormerlySerializedAs] 触发的字段迁移会在加载线程构造本特性。
            //   读取失败时安全回退（英→中→日），避免抛 UnityException；Inspector 在主线程绘制时仍能按系统语言正确本地化。
            // ⚠ Application.systemLanguage cannot be read during serialization / on the loading thread (e.g. a [FormerlySerializedAs]
            //   field migration constructs this attribute on the loading thread). On failure, fall back safely (en→zh→ja) instead of
            //   throwing a UnityException; the Inspector, drawn on the main thread, still localizes by system language.
            // ⚠ Application.systemLanguage はシリアライズ/ロードスレッドで呼べない。失敗時は安全に回退（英→中→日）し例外を投げない。
            SystemLanguage systemLanguage = LanguageOverride;
            try
            {
                if (systemLanguage == SystemLanguage.Unknown) systemLanguage = Application.systemLanguage;
            }
            catch
            {
                return GetFallbackTooltipStatic(chinese, english, japanese);
            }

            switch (systemLanguage)
            {
                case SystemLanguage.Chinese:
                case SystemLanguage.ChineseSimplified:
                case SystemLanguage.ChineseTraditional:
                    return !string.IsNullOrEmpty(chinese)
                        ? chinese
                        : GetFallbackTooltipStatic(chinese, english, japanese);

                case SystemLanguage.Japanese:
                    return !string.IsNullOrEmpty(japanese)
                        ? japanese
                        : GetFallbackTooltipStatic(chinese, english, japanese);

                default:
                    return !string.IsNullOrEmpty(english)
                        ? english
                        : GetFallbackTooltipStatic(chinese, english, japanese);
            }
        }

        private static string GetFallbackTooltipStatic(string chinese, string english, string japanese)
        {
            if (!string.IsNullOrEmpty(english)) return english;
            if (!string.IsNullOrEmpty(chinese)) return chinese;
            if (!string.IsNullOrEmpty(japanese)) return japanese;
            return "";
        }
    }
}