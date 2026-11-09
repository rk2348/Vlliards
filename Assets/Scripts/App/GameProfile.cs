using System;
using System.Collections.Generic;
using UnityEngine;

namespace Vlliards.App
{
    public enum CpuDifficulty { Easy, Normal, Hard }
    public enum GameScreen { Title, MatchSetup, Countdown, Playing, Paused, Results, Options, Help, Records, Credits, Confirm }

    [Serializable]
    public sealed class GamePreferences
    {
        public int version = 1;
        public float masterVolume = .8f, musicVolume = .3f, effectsVolume = .7f;
        public float sensitivity = .12f, fieldOfView = 80;
        public bool invertY, showGuide = true, showRadar = true, reduceMotion;
        public int graphicsQuality = 1, frameRate = 60;
        public CpuDifficulty difficulty = CpuDifficulty.Normal;
        public bool hasReadHelp;
        public bool english;

        public GamePreferences Clone() => JsonUtility.FromJson<GamePreferences>(JsonUtility.ToJson(this));
        public void Validate()
        {
            masterVolume = Safe(masterVolume, 0, 1, .8f);
            musicVolume = Safe(musicVolume, 0, 1, .3f);
            effectsVolume = Safe(effectsVolume, 0, 1, .7f);
            sensitivity = Safe(sensitivity, .03f, .3f, .12f);
            fieldOfView = Safe(fieldOfView, 65, 95, 80);
            graphicsQuality = Mathf.Clamp(graphicsQuality, 0, 2);
            if (frameRate != 30 && frameRate != 60 && frameRate != 90 && frameRate != 120) frameRate = 60;
            difficulty = (CpuDifficulty)Mathf.Clamp((int)difficulty, 0, 2);
            version = 1;
        }
        private static float Safe(float value, float min, float max, float fallback) => float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp(value, min, max);
    }

    [Serializable]
    public sealed class MatchResult
    {
        public string id, playedAtUtc;
        public bool won, practice;
        public CpuDifficulty difficulty;
        public float seconds;
        public int shots, fouls, pockets;
    }

    [Serializable]
    public sealed class GameRecords
    {
        public int matches, wins, practiceClears, totalShots, totalFouls;
        public float bestWinSeconds;
        public List<MatchResult> recent = new List<MatchResult>();
    }

    public interface IProfileStorage
    {
        string Read(string key);
        void Write(string key, string value);
    }

    public sealed class PlayerProfileStorage : IProfileStorage
    {
        public string Read(string key) => PlayerPrefs.GetString(key, "");
        public void Write(string key, string value) { PlayerPrefs.SetString(key, value); PlayerPrefs.Save(); }
    }

    public sealed class MemoryProfileStorage : IProfileStorage
    {
        private readonly Dictionary<string, string> data = new Dictionary<string, string>();
        public string Read(string key) => data.TryGetValue(key, out var value) ? value : "";
        public void Write(string key, string value) => data[key] = value;
    }

    public sealed class GameProfile
    {
        public const string PreferencesKey = "Vlliards.Preferences.v1";
        public const string RecordsKey = "Vlliards.Records.v1";
        private readonly IProfileStorage storage;
        public GamePreferences Preferences { get; private set; }
        public GameRecords Records { get; private set; }

        public GameProfile(IProfileStorage storage)
        {
            this.storage = storage;
            Preferences = new GamePreferences();
            try { if (!string.IsNullOrEmpty(storage.Read(PreferencesKey))) JsonUtility.FromJsonOverwrite(storage.Read(PreferencesKey), Preferences); }
            catch (ArgumentException) { Preferences = new GamePreferences(); }
            Preferences.Validate();
            Records = new GameRecords();
            try { if (!string.IsNullOrEmpty(storage.Read(RecordsKey))) JsonUtility.FromJsonOverwrite(storage.Read(RecordsKey), Records); }
            catch (ArgumentException) { Records = new GameRecords(); }
            if (Records.recent == null) Records.recent = new List<MatchResult>();
            Records.matches = Mathf.Max(0, Records.matches);
            Records.wins = Mathf.Clamp(Records.wins, 0, Records.matches);
        }

        public void SavePreferences(GamePreferences preferences)
        {
            Preferences = preferences.Clone();
            Preferences.Validate();
            storage.Write(PreferencesKey, JsonUtility.ToJson(Preferences));
        }

        public bool CommitResult(MatchResult result)
        {
            if (result == null || string.IsNullOrEmpty(result.id) || Records.recent.Exists(item => item.id == result.id)) return false;
            result.playedAtUtc = DateTime.UtcNow.ToString("O");
            Records.recent.Insert(0, result);
            if (Records.recent.Count > 20) Records.recent.RemoveAt(20);
            if (result.practice) { if (result.won) Records.practiceClears++; }
            else
            {
                Records.matches++;
                if (result.won)
                {
                    Records.wins++;
                    if (Records.bestWinSeconds <= 0 || result.seconds < Records.bestWinSeconds) Records.bestWinSeconds = result.seconds;
                }
            }
            Records.totalShots += result.shots;
            Records.totalFouls += result.fouls;
            storage.Write(RecordsKey, JsonUtility.ToJson(Records));
            return true;
        }

        public void ResetRecords() { Records = new GameRecords(); storage.Write(RecordsKey, JsonUtility.ToJson(Records)); }
    }
}

namespace Vlliards.App
{
    public static class GameLanguage
    {
        public static bool English { get; set; }
        private static readonly System.Collections.Generic.Dictionary<string, string> Translations = new System.Collections.Generic.Dictionary<string, string>
        {
            { "その一瞬を、狙い撃つ。", "Seize the shot." },
            { "手番なし。相手の構えを読み、9番を奪え。\n球の目線で遊ぶリアルタイム・ビリヤード。", "No turns. Read your opponent and claim the 9.\nReal-time billiards from the ball's perspective." },
            { "CPUと対戦", "Play vs CPU" },
            { "ひとりで練習", "Practice solo" },
            { "あそび方", "How to play" },
            { "オプション", "Options" },
            { "戦績", "Records" },
            { "クレジット", "Credits" },
            { "終了", "Quit" },
            { "準備ができたら、テーブルへ。", "Ready? Step up to the table." },
            { "はじめての方は「あそび方」から。", "New here? Start with How to play." },
            { "対戦 ", "Matches " },
            { " 回   /   勝率 ", "   /   Win rate " },
            { "ベスト ", "Best " },
            { "対戦をはじめる", "Set up a match" },
            { "相手の構えを読み、自分のタイミングで撃つ。", "Read your opponent. Shoot on your own timing." },
            { "CPUの強さ", "CPU difficulty" },
            { "やさしい", "Easy" },
            { "ふつう", "Normal" },
            { "むずかしい", "Hard" },
            { "やさしい：長めに構える、狙いに余裕のある相手\nふつう：基本の駆け引きを楽しめる相手\nむずかしい：素早く正確に狙う相手", "Easy: longer preparation and more forgiving aim\nNormal: a balanced challenge\nHard: quick preparation and precise aim" },
            { "共通ルール：発射後3秒のクールタイム / ファウルは5秒停止\n最小番号に最初に当て、合法的に9番を入れると勝利。", "3-second shot cooldown / 5-second foul penalty\nHit the lowest ball first. Legally pocket the 9 to win." },
            { "対戦スタート", "Start match" },
            { "戻る", "Back" },
            { "PRACTICE / ひとりで練習", "PRACTICE / Solo play" },
            { "マウスで狙い、長押しして離すと発射。", "Aim with the mouse. Hold to draw back; release to shoot." },
            { "キャンセル", "Cancel" },
            { "一時停止", "Paused" },
            { "テーブルの時間は止まっています。", "Time at the table is paused." },
            { "ゲームに戻る", "Resume" },
            { "最初からやり直す", "Restart" },
            { "タイトルに戻る", "Return to title" },
            { "Escキーでもゲームに戻れます。", "Press Esc to resume." },
            { "9番を合法的にポケットしました。", "You legally pocketed the 9 ball." },
            { "相手が9番をポケットしました。次の一戦へ。", "Your opponent pocketed the 9. Try another match." },
            { "勝利を、その手に。", "Victory is in your hands." },
            { "次は、その一瞬を。", "Make the next shot count." },
            { "練習のクリア記録を保存しました。", "Your practice clear has been saved." },
            { "対戦結果を戦績に保存しました。", "Your match result has been saved." },
            { "もう一度練習する", "Practice again" },
            { "もう一度対戦する", "Play again" },
            { "変更を確認し、「適用」で保存します。", "Preview changes, then select Apply to save." },
            { "サウンド", "Sound" },
            { "操作", "Controls" },
            { "画面", "Display" },
            { "マスター音量", "Master volume" },
            { "効果音・操作音", "Effects & UI volume" },
            { "音量は変更中もプレビューできます。", "Volume changes can be heard immediately." },
            { "視点感度", "Mouse sensitivity" },
            { "視野角", "Field of view" },
            { "上下の視点操作を反転", "Invert vertical look" },
            { "照準・自分のガイドを表示", "Show crosshair and aim guide" },
            { "画質", "Graphics quality" },
            { "軽量", "Low" },
            { "標準", "Medium" },
            { "高画質", "High" },
            { "フレームレート上限", "Frame rate limit" },
            { "テーブルレーダーを表示", "Show table radar" },
            { "メニュー背景の動きを抑える", "Reduce menu background motion" },
            { "初期値", "Defaults" },
            { "適用", "Apply" },
            { "01 / 球の目線で動く", "01 / Move and line up your shot" },
            { "02 / 9番を狙え", "02 / Aim for the 9 ball" },
            { "03 / 相手の構えを読む", "03 / Read your opponent" },
            { "WASD：見ている方向に移動\nマウス：視点を動かして照準\n左クリック長押し：キューを引いて溜める\nボタンを離す：狙った方向に発射\nSpace：一定の力で素早く発射\nEsc：一時停止・オプション", "WASD: move relative to your view\nMouse: look and aim\nHold left click: pull back the cue; camera pulls out\nRelease: strike the ball in your aim direction\nSpace: quick shot at fixed power\nEsc: pause and options" },
            { "手番はありません。発射後3秒で、また打てます。\n最初に当てるのは、台に残る最小番号の球。\nその後に入球、またはいずれかの球のクッション接触が必要です。\n空振り・番号違い・スクラッチは5秒停止。\n合法的に9番を入れた側が勝利します。\nファウルと同時に入った9番は台に戻ります。", "There are no turns. Shoot again after 3 seconds.\nHit the lowest-numbered remaining ball first.\nThen pocket a ball or make any ball contact a cushion.\nA miss, wrong first ball, or scratch freezes you for 5 seconds.\nLegally pocket the 9 ball to win.\nA 9 ball pocketed on a foul is returned to the table." },
            { "相手のキュー・手の動きとオレンジ色のリングが、発射の合図。\nCPUは構えてから打ち、最後の瞬間には狙いを変えません。\n相手が狙う球を先に動かすか、入球を狙うか。\n自分と相手のクールタイムを見て、タイミングを選びましょう。\n「ひとりで練習」ではCPUなしで入球を試せます。", "The cue, hands, and orange ring signal an incoming shot.\nThe CPU prepares before shooting and commits to its aim.\nMove its target ball first, or try to pocket your own.\nWatch both cooldowns and choose your timing.\nPractice solo lets you play without the CPU." },
            { "感度・視野角・ガイドは「オプション」で調整できます。", "Adjust sensitivity, field of view, and guides in Options." },
            { "前へ", "Previous" },
            { "閉じる", "Close" },
            { "次へ", "Next" },
            { "この端末に保存された対戦と練習の記録です。", "Match and practice results saved on this device." },
            { "   /   練習クリア ", "   /   Practice clears " },
            { " 回", " times" },
            { "最近のプレイ", "Recent games" },
            { "まだ記録はありません。最初の一戦を始めましょう。", "No results yet. Play your first match!" },
            { "練習", "Practice" },
            { "記録をリセット", "Reset records" },
            { "遊んでいただき、ありがとうございます。", "Thank you for playing." },
            { "実行する", "Confirm" },
            { "長押し → 離して発射", "Hold to draw back → release to shoot" },
            { "WASD 移動   マウス 視点\nSpace 発射   Esc 一時停止", "WASD Move   Mouse Aim\nSpace Shoot   Esc Pause" },
            { "   入球 ", "   Pocketed " },
            { "停止中 ", "Frozen " },
            { "構え中 ", "Aiming " },
            { "待機 ", "Cooldown " },
            { "ファウル停止 ", "Foul penalty " },
            { "READY / 発射できます", "READY / Shoot now" },
            { "CPU 構え中", "CPU aiming" },
            { "タイトルに戻りますか？", "Return to title?" },
            { "進行中の対戦を終了します。この対戦は戦績に記録されません。", "End the current match? This match will not be added to your records." },
            { "最初からやり直しますか？", "Restart the match?" },
            { "現在の盤面をリセットします。オプションと過去の戦績は保持されます。", "Reset the current table. Your options and previous records will be kept." },
            { "設定を初期値に戻しますか？", "Restore default options?" },
            { "戦績は削除されません。「適用」で設定を保存します。", "Your records will be kept. Select Apply to save the settings." },
            { "戦績をリセットしますか？", "Reset all records?" },
            { "保存された対戦記録と自己ベストを削除します。この操作は取り消せません。", "Delete saved match results and your personal best. This cannot be undone." },
            { "ゲームを終了しますか？", "Quit the game?" },
            { "保存済みの設定と戦績は次回も引き継がれます。", "Your saved settings and records will be available next time." },
            { "最小番号の球から狙い、9番を入れよう。ファウルは5秒停止。", "Hit the lowest ball first, then pocket the 9. Fouls freeze you for 5 seconds." },
            { "スクラッチ", "Scratch" },
            { "最小番号以外の球に最初に接触", "Wrong first ball" },
            { "的球への接触なし", "No object ball contact" },
            { "クッションへの接触・入球なし", "No cushion contact or pocket" },
            { "あなた", "You" },
            { "のファウル：", " fouled: " },
            { "（", " (" },
            { "秒停止）", "s frozen)" }
        };
        public static string Text(string japanese)
        {
            string translated;
            return English && Translations.TryGetValue(japanese, out translated) ? translated : japanese;
        }
    }
}
