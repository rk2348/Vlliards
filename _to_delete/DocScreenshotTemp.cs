#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

// README用スクリーンショット撮影の一時ツール（撮影後に削除予定）。Play中に F9 で Game 画面を docs/images に保存。
public static class DocScreenshotTemp
{
    [MenuItem("Vlliards/Docs/Capture Screenshot _F9")]
    static void Capture()
    {
        Directory.CreateDirectory("docs/images");
        string n = "docs/images/shot_" + System.DateTime.Now.ToString("HHmmss") + ".png";
        ScreenCapture.CaptureScreenshot(n);
        Debug.Log("captured " + n);
    }
}
#endif
