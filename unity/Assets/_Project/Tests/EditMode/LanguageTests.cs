using Nendo.Core;
using Nendo.Game;
using NUnit.Framework;

namespace Nendo.Tests
{
    /// <summary>T-116：言語（R-TECH-08）。最初はブラウザの言語、設定で選んだらそれ。</summary>
    public class LanguageTests
    {
        [TearDown]
        public void Reset()
        {
            GameSettings.BrowserLanguageOverride = null;
            GameSettings.InMemoryOnly = false;
            Tune.Text.Current = TextTable.Lang.Ja;
        }

        [Test]
        public void FirstLaunch_FollowsBrowser()
        {
            GameSettings.InMemoryOnly = true;
            GameSettings.BrowserLanguageOverride = "en-US";
            GameSettings.Load();
            Assert.AreEqual(TextTable.Lang.En, Tune.Text.Current);
            Assert.AreEqual("Continue", Tune.T("title.continue"));
            GameSettings.BrowserLanguageOverride = "ja";
            GameSettings.Load();
            Assert.AreEqual(TextTable.Lang.Ja, Tune.Text.Current);
            Assert.AreEqual("続きから", Tune.T("title.continue"));
        }

        [Test] // 設定で選んだ言語は、ブラウザの言語より先
        public void Setting_WinsOverBrowser()
        {
            GameSettings.InMemoryOnly = true;
            GameSettings.BrowserLanguageOverride = "ja-JP";
            GameSettings.Load();
            GameSettings.Set(s => s.lang = "en");
            Assert.AreEqual(TextTable.Lang.En, Tune.Text.Current);
            GameSettings.Set(s => s.lang = "");   // 「自動」に戻すと、またブラウザの言語
            Assert.AreEqual(TextTable.Lang.Ja, Tune.Text.Current);
        }

        [Test] // ブラウザの言語の書き方いろいろ（大文字・地域つき・空）
        public void BrowserCodes()
        {
            Assert.AreEqual(TextTable.Lang.Ja, TextTable.FromBrowser("JA"));
            Assert.AreEqual(TextTable.Lang.Ja, TextTable.FromBrowser("ja-JP"));
            Assert.AreEqual(TextTable.Lang.En, TextTable.FromBrowser("en-GB"));
            Assert.AreEqual(TextTable.Lang.En, TextTable.FromBrowser("zh-CN"));
            Assert.AreEqual(TextTable.Lang.En, TextTable.FromBrowser(null));
        }
    }
}
