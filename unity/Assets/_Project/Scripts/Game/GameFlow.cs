using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 画面の流れ（設計 2、R-UI、T-115）：タイトル → ゲーム中 ⇄ メニュー（止まる）→ タイトルへ。
    /// タイトルの間とメニューの間は、シミュレーションを止め、時間も止める（UI は時間に関係なく動く）。
    /// </summary>
    public enum FlowState { Title, Playing, Paused }

    /// <summary>場面を作り直したとき、何から始めるか。</summary>
    public enum BootMode { Title, Continue, New }

    public static class GameFlow
    {
        public static FlowState State { get; private set; } = FlowState.Playing;
        public static BootMode NextBoot = BootMode.Title;
        public static event System.Action Changed;

        /// <summary>縦持ちのスマホ（「横にしてね」、R-UI-07）：どの画面でも止める。画面の流れ（State）は変えない。</summary>
        public static bool Blocked { get; private set; }

        public static void Set(FlowState s)
        {
            State = s;
            Apply();
            Changed?.Invoke();
        }

        public static void SetBlocked(bool blocked)
        {
            if (Blocked == blocked) return;
            Blocked = blocked;
            Apply();
            Changed?.Invoke();
        }

        static void Apply()
        {
            if (SimLoop.Instance != null) SimLoop.Instance.Paused = State != FlowState.Playing || Blocked;
            Time.timeScale = State == FlowState.Paused || Blocked ? 0f : 1f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { State = FlowState.Playing; NextBoot = BootMode.Title; Changed = null; Blocked = false; }
    }

    /// <summary>
    /// 設定（R-UI-05）。保存データとは別の場所（PlayerPrefs の nendo.settings）に入れる：「はじめから」で消えないように。
    /// 言語・視点の速さ・画質はすぐ効く。音量は、音を入れたら（T-2xx）使う。
    /// </summary>
    public static class GameSettings
    {
        public const string Key = "nendo.settings";
        public static SaveData.Settings Current { get; private set; } = new SaveData.Settings();
        public static event System.Action Changed;
        /// <summary>テスト用：PlayerPrefs に書かない。</summary>
        public static bool InMemoryOnly;
        public const float BaseLookSensitivity = 0.12f;   // LiveInput のはじめの値（Q002）

        public static void Load()
        {
            var s = new SaveData.Settings();
            if (!InMemoryOnly && PlayerPrefs.HasKey(Key))
            {
                try { JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(Key), s); }
                catch (System.Exception) { s = new SaveData.Settings(); }
            }
            SettingsRules.Normalize(s);
            Current = s;
            Apply();
        }

        public static void Set(System.Action<SaveData.Settings> change)
        {
            change(Current);
            SettingsRules.Normalize(Current);
            if (!InMemoryOnly) { PlayerPrefs.SetString(Key, JsonUtility.ToJson(Current)); PlayerPrefs.Save(); }
            Apply();
        }

        public static void Apply()
        {
            Tune.Text.Current = SettingsRules.EffectiveLang(Current.lang, BrowserLanguage());
            if (SimLoop.Instance != null && SimLoop.Instance.Source is LiveInput live)
                live.LookSensitivity = BaseLookSensitivity * Current.look;
            var q = SettingsRules.EffectiveQuality(Current.quality, Application.isMobilePlatform);
            int level = System.Array.IndexOf(QualitySettings.names, q == "high" ? "High" : "Low");
            if (level >= 0 && QualitySettings.GetQualityLevel() != level) QualitySettings.SetQualityLevel(level, true);
            Changed?.Invoke();
        }

        /// <summary>
        /// ブラウザの言語（"ja-JP" など。T-116）。WebGL ではブラウザの設定（navigator.languages）を読み、
        /// エディターやほかの機械では端末の言語にする。テストでは BrowserLanguageOverride で決める。
        /// </summary>
        public static string BrowserLanguage()
        {
            if (BrowserLanguageOverride != null) return BrowserLanguageOverride;
#if UNITY_WEBGL && !UNITY_EDITOR
            try { return NendoBrowserLanguage() ?? ""; } catch (System.Exception) { return ""; }
#else
            return Application.systemLanguage == SystemLanguage.Japanese ? "ja" : "en";
#endif
        }

        public static string BrowserLanguageOverride;

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern string NendoBrowserLanguage();
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Current = new SaveData.Settings(); Changed = null; InMemoryOnly = false; BrowserLanguageOverride = null; }
    }
}
