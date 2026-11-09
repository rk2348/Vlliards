using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Vlliards.App;

namespace Vlliards.Desktop
{
    public sealed partial class DesktopGame : IGameSession
    {
        [SerializeField] private TMP_FontAsset uiFont;
        private GameShell shell;
        private GamePreferences appliedPreferences;
        private bool titleCamera, practiceMode;
        private CpuDifficulty activeDifficulty = CpuDifficulty.Normal;
        private int playerFouls, playerPocketed;
        private float baseCpuWindup, previousListenerVolume;
        private AudioSource musicPlayer;
        private RenderPipelineAsset previousPipeline;
        private UniversalRenderPipelineAsset runtimePipeline;
        private RadarBlip[] radarBlips;

        private void InitializeApplication(bool transient)
        {
            baseCpuWindup = cpuWindupSeconds;
            previousListenerVolume = AudioListener.volume;
            previousPipeline = QualitySettings.renderPipeline;
            shell = gameObject.AddComponent<GameShell>();
            shell.Initialize(this, uiFont, view, transient ? new MemoryProfileStorage() : null);
        }

        private System.Collections.IEnumerator VerifyApplicationFlow()
        {
            yield return null;
            bool passed = shell.Screen == GameScreen.Title && paused && titleCamera;
            shell.ShowMatchSetup();
            passed &= shell.Screen == GameScreen.MatchSetup;
            shell.StartMatch(true);
            float deadline = Time.realtimeSinceStartup + 10;
            while (!shell.IsPlaying && Time.realtimeSinceStartup < deadline) yield return null;
            passed &= shell.IsPlaying && !paused && practiceMode;
            shell.Pause();
            passed &= shell.Screen == GameScreen.Paused && paused;
            shell.Resume();
            passed &= shell.IsPlaying && !paused;
            shell.ShowTitleNow();
            passed &= shell.Screen == GameScreen.Title && paused && titleCamera;
            Debug.Log(passed ? "Application flow smoke test passed." : "Application flow smoke test failed.");
#if UNITY_EDITOR
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(passed ? 0 : 1);
            else UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit(passed ? 0 : 1);
#endif
        }

        private System.Collections.IEnumerator CaptureApplicationPreview()
        {
            var previewTarget = new RenderTexture(1600, 900, 24);
            view.targetTexture = previewTarget;
            var previewCanvas = shell.GetComponentInChildren<Canvas>();
            previewCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            previewCanvas.worldCamera = view;
            previewCanvas.planeDistance = .15f;
            view.nearClipPlane = .01f;
            // The title pauses simulation, so preview preparation must use real time.
            yield return new WaitForSecondsRealtime(1);
            shell.ShowTitleNow();
            yield return new WaitForSecondsRealtime(.4f);
            Canvas.ForceUpdateCanvases();
            string directory = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../Artifacts"));
            System.IO.Directory.CreateDirectory(directory);
            CaptureApplicationFrame(System.IO.Path.Combine(directory, "ApplicationPreview.png"));
            shell.ShowMatchSetup();
            yield return new WaitForSecondsRealtime(.4f);
            CaptureApplicationFrame(System.IO.Path.Combine(directory, "MatchSetupPreview.png"));
            shell.StartMatch(true);
            float deadline = Time.realtimeSinceStartup + 10;
            while (!shell.IsPlaying && Time.realtimeSinceStartup < deadline) yield return null;
            yield return new WaitForSecondsRealtime(.4f);
            CaptureApplicationFrame(System.IO.Path.Combine(directory, "MatchHudPreview.png"));
            view.targetTexture = null;
            previewTarget.Release(); Destroy(previewTarget);
            yield return null;
            yield return new WaitForSecondsRealtime(1);
#if UNITY_EDITOR
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
            else UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void CaptureApplicationFrame(string path)
        {
            // Overlay canvases are not captured by Camera.Render in batch mode.
            var canvas = shell.GetComponentInChildren<Canvas>();
            var oldMode = canvas.renderMode;
            var oldCamera = canvas.worldCamera;
            float oldDistance = canvas.planeDistance;
            var oldTarget = view.targetTexture;
            float oldNearClip = view.nearClipPlane;
            var oldActive = RenderTexture.active;
            var targetTexture = new RenderTexture(1600, 900, 24);
            var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            try
            {
                view.targetTexture = targetTexture;
                view.nearClipPlane = .01f;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = view;
                canvas.planeDistance = .15f;
                Canvas.ForceUpdateCanvases();
                foreach (var text in canvas.GetComponentsInChildren<TMP_Text>()) text.ForceMeshUpdate();
                view.Render();
                RenderTexture.active = targetTexture;
                image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                image.Apply();
                System.IO.File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally
            {
                canvas.renderMode = oldMode; canvas.worldCamera = oldCamera; canvas.planeDistance = oldDistance;
                view.targetTexture = oldTarget; RenderTexture.active = oldActive;
                view.nearClipPlane = oldNearClip;
                Destroy(image); targetTexture.Release(); Destroy(targetTexture);
            }
        }

        public void BeginMatch(bool practice, CpuDifficulty difficulty)
        {
            practiceMode = practice;
            activeDifficulty = difficulty;
            titleCamera = false;
            cpuWindupSeconds = Mathf.Max(.35f, baseCpuWindup * (difficulty == CpuDifficulty.Easy ? 1.45f : difficulty == CpuDifficulty.Hard ? .84f : 1));
            view.fieldOfView = appliedPreferences?.fieldOfView ?? 80;
            foreach (var renderer in player.GetComponentsInChildren<Renderer>()) renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            RestartMatch();
        }

        public void SetPaused(bool value)
        {
            if (value) MobileControlPad.ResetInput();
            paused = value;
            charging = false; charge = 0;
            Time.timeScale = value ? 0 : 1;
            SetMouseCapture(!value && !finished);
            if (value) aimLine.enabled = false;
        }

        public void ReturnToTitle()
        {
            practiceMode = false;
            activeDifficulty = CpuDifficulty.Normal;
            cpuWindupSeconds = baseCpuWindup > 0 ? baseCpuWindup : .9f;
            RestartMatch();
            titleCamera = true;
            foreach (var renderer in player.GetComponentsInChildren<Renderer>()) renderer.shadowCastingMode = ShadowCastingMode.On;
            SetPaused(true);
        }

        public void ApplyPreferences(GamePreferences preferences)
        {
            appliedPreferences = preferences.Clone(); appliedPreferences.Validate();
            mouseSensitivity = appliedPreferences.sensitivity;
            if (view != null) view.fieldOfView = titleCamera ? 54 : appliedPreferences.fieldOfView;
            AudioListener.volume = appliedPreferences.masterVolume;
            if (musicPlayer != null) musicPlayer.volume = appliedPreferences.musicVolume * .3f;
            Application.targetFrameRate = appliedPreferences.frameRate;
            QualitySettings.vSyncCount = 0;
            if (runtimePipeline == null)
            {
                var current = QualitySettings.renderPipeline != null ? QualitySettings.renderPipeline : GraphicsSettings.defaultRenderPipeline;
                if (current is UniversalRenderPipelineAsset source)
                {
                    runtimePipeline = Instantiate(source);
                    runtimePipeline.name = "Vlliards runtime quality";
                }
            }
            if (runtimePipeline != null)
            {
                int quality = appliedPreferences.graphicsQuality;
                runtimePipeline.renderScale = quality == 0 ? .7f : quality == 1 ? .85f : 1;
                runtimePipeline.msaaSampleCount = quality == 0 ? 1 : quality == 1 ? 2 : 4;
                runtimePipeline.shadowDistance = quality == 0 ? 0 : quality == 1 ? 20 : 40;
                QualitySettings.renderPipeline = runtimePipeline;
            }
        }

        public GameSnapshot CaptureSnapshot()
        {
            if (radarBlips == null || radarBlips.Length != balls.Count) radarBlips = new RadarBlip[balls.Count];
            for (int i = 0; i < balls.Count; i++)
                radarBlips[i] = new RadarBlip { number = balls[i].Number, position = balls[i].transform.position, visible = !balls[i].Potted && balls[i].gameObject.activeInHierarchy };
            return new GameSnapshot
            {
                finished = finished, playerWon = winner == player, practice = practiceMode, elapsed = elapsed,
                playerCooldown = player.CooldownRemaining, playerFreeze = player.FreezeRemaining,
                cpuCooldown = opponent.CooldownRemaining, cpuFreeze = opponent.FreezeRemaining,
                cpuAiming = cpuWindingUp, cpuPreparation = cpuWindingUp ? Mathf.Clamp01((Time.time - cpuWindupAt) / cpuWindupSeconds) : 0,
                charge = charge, charging = charging, nextTarget = MinimumTarget(), shots = shots, fouls = playerFouls, pocketed = playerPocketed,
                cueContactPoint = cueContactPoint,
                notice = Time.unscaledTime < noticeUntil ? notice : "", balls = radarBlips
            };
        }

        private void RenderTitleCamera()
        {
            float drift = appliedPreferences != null && appliedPreferences.reduceMotion ? 0 : Mathf.Sin(Time.unscaledTime * .06f) * .2f;
            view.transform.position = new Vector3(-2 + drift, 3.2f, -6.8f);
            // Leave space for the menu on the left; show all six pockets on the right.
            view.transform.LookAt(new Vector3(-2, 0, 2));
            view.fieldOfView = 60;
        }

        private void DisposeApplication()
        {
            if (shell == null) return;
            AudioListener.volume = previousListenerVolume;
            QualitySettings.renderPipeline = previousPipeline;
            if (runtimePipeline != null) Destroy(runtimePipeline);
        }

        private float CpuAimError => activeDifficulty == CpuDifficulty.Easy ? 5.5f : activeDifficulty == CpuDifficulty.Hard ? .45f : 1.5f;
        private float CpuRecoveryDelay => activeDifficulty == CpuDifficulty.Easy ? 1.3f : activeDifficulty == CpuDifficulty.Hard ? .25f : .6f;
    }
}
