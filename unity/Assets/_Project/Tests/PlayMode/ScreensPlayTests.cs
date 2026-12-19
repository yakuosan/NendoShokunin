using System.Collections;
using Nendo.Core;
using Nendo.Game;
using Nendo.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Nendo.Tests
{
    /// <summary>T-115：タイトル・メニュー・地図・記録・設定（R-UI-01、03〜05）。</summary>
    public class ScreensPlayTests
    {
        static int runId;
        Scene scene;
        VillageBootstrap boot;
        GameScreens ui;
        MemorySaveStore store;
        int reloads;

        IEnumerator Make(BootMode mode, string saveJson = null)
        {
            scene = SceneManager.CreateScene("Screens" + (++runId));
            SceneManager.SetActiveScene(scene);
            store = new MemorySaveStore { Json = saveJson };
            reloads = 0;
            GameScreens.Reload = () => reloads++;
            GameSettings.InMemoryOnly = true;
            VillageBootstrap.StoreOverride = store;
            GameFlow.NextBoot = mode;
            boot = new GameObject("Boot").AddComponent<VillageBootstrap>();
            VillageBootstrap.StoreOverride = null;
            ui = new GameObject("Screens").AddComponent<GameScreens>();
            yield return null;
            yield return null;
        }

        IEnumerator Done()
        {
            GameFlow.Set(FlowState.Playing);
            Tune.Text.Current = TextTable.Lang.Ja;
            GameScreens.Reload = () => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            Object.Destroy(boot.gameObject);
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        static string SaveWithProgress()
        {
            var p = new GameProgress();
            p.UnlockMold("ladder");
            p.RestoreFountain("green");
            p.CollectDrop("r1.drop1");
            p.CollectDrop("r1.drop2");
            p.LastSpring = Village.SpringId;
            return SaveSystem.Encode(SaveCodec.Capture(p, 3, 10, null, TutorialStep.Done));
        }

        [UnityTest] // R-UI-01：保存がないときは「続きから」を出さない。タイトルの間はゲームが止まっている
        public IEnumerator Title_NoSave()
        {
            yield return Make(BootMode.Title);
            Assert.AreEqual(GameScreens.Panel.Title, ui.Current);
            Assert.AreEqual(FlowState.Title, GameFlow.State);
            Assert.IsTrue(SimLoop.Instance.Paused);
            Assert.IsFalse(ui.ContinueShown);
            ui.NewGame();   // 保存がないので、確認なしで始まる
            yield return null;
            Assert.AreEqual(FlowState.Playing, GameFlow.State);
            Assert.AreEqual(GameScreens.Panel.None, ui.Current);
            Assert.AreEqual(BootMode.New, boot.Mode);
            yield return Done();
        }

        [UnityTest] // 保存があると「続きから」と、横に記録（色の割合と型の数）。押すと続きから作り直す
        public IEnumerator Title_WithSave_Continue()
        {
            yield return Make(BootMode.Title, SaveWithProgress());
            Assert.IsTrue(ui.ContinueShown);
            StringAssert.Contains("22%", ui.ContinueRecordText);
            StringAssert.Contains("3/9", ui.ContinueRecordText);
            ui.Continue();
            Assert.AreEqual(1, reloads);
            Assert.AreEqual(BootMode.Continue, GameFlow.NextBoot);
            GameFlow.NextBoot = BootMode.Title;
            yield return Done();
        }

        [UnityTest] // 保存があるときの「はじめから」は確認の窓。はじめは「やめる」を選んでおく。はじめからにすると保存が消える
        public IEnumerator NewGame_Confirms()
        {
            yield return Make(BootMode.Title, SaveWithProgress());
            ui.NewGame();
            yield return null;
            Assert.AreEqual(GameScreens.Panel.Confirm, ui.Current);
            Assert.IsNotNull(ui.Selected);
            Assert.AreEqual("Cancel", ui.Selected.name, "はじめは安全な「やめる」");
            ui.Back();   // Esc・やめる → タイトルに戻る（消さない）
            Assert.AreEqual(GameScreens.Panel.Title, ui.Current);
            Assert.IsNotNull(store.Json);
            ui.NewGame();
            ui.ConfirmNew();
            yield return null;
            Assert.IsNull(store.Json, "保存を消した");
            Assert.AreEqual(FlowState.Playing, GameFlow.State);
            yield return Done();
        }

        [UnityTest] // R-UI-03：メニューを開くとゲームが止まる。地図と記録が見られる。閉じると動く
        public IEnumerator Menu_PausesAndShowsMapAndRecords()
        {
            yield return Make(BootMode.New);
            Assert.AreEqual(FlowState.Playing, GameFlow.State);
            ui.Back();   // ゲーム中の Esc はメニューを開く
            Assert.AreEqual(GameScreens.Panel.Menu, ui.Current);
            Assert.AreEqual(FlowState.Paused, GameFlow.State);
            Assert.IsTrue(SimLoop.Instance.Paused);
            Assert.AreEqual(0f, Time.timeScale);
            ui.Show(GameScreens.Panel.Map);
            yield return null;
            Assert.AreEqual(5, ui.MapFogCount, "まだ行っていない地方（1〜5）は霧");
            Assert.AreEqual(1, ui.MapSpringIcons, "村の粘土の泉だけ（地方1 はまだ）");
            MapLayout.ToMap(boot.Player.transform.position.x, boot.Player.transform.position.z, out float px, out float py);
            Assert.AreEqual(new Vector2(px, py), ui.MapPlayerAt, "今いる場所");
            ui.Back();
            Assert.AreEqual(GameScreens.Panel.Menu, ui.Current);
            ui.Show(GameScreens.Panel.Records);
            yield return null;
            Assert.AreEqual("0%", ui.RecordsColorText);
            Assert.AreEqual("0", ui.RecordsEnemiesText);
            ui.Back();
            ui.Back();   // メニューで Esc → 閉じる
            Assert.AreEqual(GameScreens.Panel.None, ui.Current);
            Assert.AreEqual(FlowState.Playing, GameFlow.State);
            Assert.AreEqual(1f, Time.timeScale);
            yield return Done();
        }

        [UnityTest] // タイトルへ：保存してから、タイトルで作り直す（確認は出さない）
        public IEnumerator ToTitle_SavesFirst()
        {
            yield return Make(BootMode.New);
            ui.OpenMenu();
            int before = store.Writes;
            ui.ToTitle();
            Assert.AreEqual(before + 1, store.Writes, "自動で保存");
            Assert.AreEqual(1, reloads);
            Assert.AreEqual(BootMode.Title, GameFlow.NextBoot);
            yield return Done();
        }

        [UnityTest] // R-UI-05：言語はすぐ変わる（ボタンの文も）。視点の速さは操作に効く
        public IEnumerator Settings_ApplyImmediately()
        {
            yield return Make(BootMode.New);
            ui.OpenMenu();
            ui.OpenSettings(GameScreens.Panel.Menu);
            Assert.AreEqual(GameScreens.Panel.Settings, ui.Current);
            GameSettings.Set(s => s.lang = "en");
            yield return null;
            Assert.AreEqual(TextTable.Lang.En, Tune.Text.Current);
            var mapLabel = ui.transform.Find("ScreensCanvas/Menu/Map/Label").GetComponent<TMP_Text>();
            Assert.AreEqual("Map", mapLabel.text);
            GameSettings.Set(s => s.lang = "ja");
            Assert.AreEqual("地図", mapLabel.text);
            ui.LookSlider.value = 2f;
            var live = (LiveInput)SimLoop.Instance.Source;
            Assert.AreEqual(GameSettings.BaseLookSensitivity * 2f, live.LookSensitivity, 0.0001f);
            GameSettings.Set(s => s.look = 1f);
            ui.Back();
            Assert.AreEqual(GameScreens.Panel.Menu, ui.Current, "メニューから開いた設定は、メニューへ戻る");
            yield return Done();
        }
    }
}
