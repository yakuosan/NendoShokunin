using System.Collections;
using System.Collections.Generic;
using Nendo.Core;
using Nendo.Game;
using Nendo.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Nendo.Tests
{
    /// <summary>T-117：縦持ちのスマホでは「横にしてね」を出して止める（R-UI-07）。横にすると、もとに戻る。</summary>
    public class RotatePlayTests
    {
        static int runId;

        [UnityTest]
        public IEnumerator Portrait_BlocksAndRestores()
        {
            var scene = SceneManager.CreateScene("Rotate" + (++runId));
            SceneManager.SetActiveScene(scene);
            var loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            loop.Source = new ReplayInput(new List<InputFrame>());
            GameFlow.Set(FlowState.Playing);
            var overlay = new GameObject("Rotate").AddComponent<RotateOverlay>();
            RotateOverlay.ForcePortrait = false;
            yield return null;
            yield return null;
            Assert.IsFalse(overlay.Showing);
            Assert.IsFalse(loop.Paused);

            RotateOverlay.ForcePortrait = true;
            yield return null;
            Assert.IsTrue(overlay.Showing, "縦にすると出る");
            Assert.IsTrue(loop.Paused, "ゲームが止まる");
            Assert.AreEqual(0f, Time.timeScale);
            Assert.AreEqual(FlowState.Playing, GameFlow.State, "画面の流れは変えない");

            RotateOverlay.ForcePortrait = false;
            yield return null;
            Assert.IsFalse(overlay.Showing, "横にすると消える");
            Assert.IsFalse(loop.Paused, "ゲームに戻る");
            Assert.AreEqual(1f, Time.timeScale);

            // メニューを開いていたときは、横にしてもメニューのまま（止まったまま）
            GameFlow.Set(FlowState.Paused);
            RotateOverlay.ForcePortrait = true;
            yield return null;
            RotateOverlay.ForcePortrait = false;
            yield return null;
            Assert.IsTrue(loop.Paused);
            Assert.AreEqual(0f, Time.timeScale);
            GameFlow.Set(FlowState.Playing);

            RotateOverlay.ForcePortrait = null;
            Object.Destroy(overlay.gameObject);
            yield return null;
            Assert.IsFalse(GameFlow.Blocked);
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        [Test] // PC では、ウィンドウが縦長でも出さない（スマホのときだけ）
        public void OnlyOnMobile()
        {
            RotateOverlay.ForcePortrait = null;
            RotateOverlay.ForceMobile = false;
            if (!Application.isMobilePlatform) Assert.IsFalse(RotateOverlay.IsPortrait());
        }
    }
}
