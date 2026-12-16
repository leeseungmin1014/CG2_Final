using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 기말보고서 문제 2 — Web 빌드 세 조건.
///   Ⓐ 최종   : 모두 켠 내 게임
///   Ⓑ 하나 끔 : 에디터 비용이 가장 큰 것 = 8주차 그림자 (SetPass +20 · DrawCalls +8 · +3.95 MB)
///   Ⓒ 또 하나 : 두 번째 = 7주차 노멀 맵 (렌더 텍스처 +3 · DrawCalls +10 · +7.9 MB)
/// 원본 씬은 건드리지 않는다 — 조건을 적용한 복사본 씬으로 빌드한다.
/// 사용: -executeMethod CG2WebBuild.BuildAll  (측정용 Development 3개 + 크기 · 첫 화면용 Release 3개)
/// </summary>
public static class CG2WebBuild
{
    const string GAME = "Assets/Scenes/SampleScene.unity";
    const string TEMP = "Assets/CG2Auto/BuildTemp";
    const string OUT = "Builds";

    [MenuItem("CG2 Auto/Web 빌드 — 3조건 × (측정용 · 배포용)")]
    public static void BuildAll()
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);
        foreach (var c in new[] { "A", "B", "C" })
        {
            Build(c, dev: true);
            Build(c, dev: false);
        }
        AssetDatabase.DeleteAsset(TEMP);
        Debug.Log("[AUTO] Web 빌드 6개 끝");
    }

    public static void Build(string cond, bool dev)
    {
        var scene = EditorSceneManager.OpenScene(GAME);
        Apply(cond, out string summary);
        if (dev) new GameObject("CG2 Web Meter").AddComponent<CG2WebMeter>().condition = cond;
        Directory.CreateDirectory(TEMP);
        string temp = $"{TEMP}/Game_{cond}.unity";
        EditorSceneManager.SaveScene(scene, temp, true);

        PlayerSettings.WebGL.compressionFormat = dev ? WebGLCompressionFormat.Disabled : WebGLCompressionFormat.Brotli;
        PlayerSettings.WebGL.decompressionFallback = false;
        PlayerSettings.WebGL.dataCaching = false;   // 첫 화면 시간을 매번 같은 조건(캐시 없음)으로
        PlayerSettings.colorSpace = ColorSpace.Linear;

        string path = $"{OUT}/Web_{cond}_{(dev ? "dev" : "release")}";
        var opt = new BuildPlayerOptions
        {
            scenes = new[] { temp },
            locationPathName = path,
            target = BuildTarget.WebGL,
            options = dev ? BuildOptions.Development : BuildOptions.None,
        };
        var t0 = DateTime.Now;
        var report = BuildPipeline.BuildPlayer(opt);
        long bytes = 0;
        if (Directory.Exists(path)) foreach (var f in Directory.GetFiles(path, "*", SearchOption.AllDirectories)) bytes += new FileInfo(f).Length;
        Debug.Log($"[BUILD] {cond} {(dev ? "dev" : "release")} · {report.summary.result} · {bytes / 1048576.0:0.00} MB · {(DateTime.Now - t0).TotalSeconds:0}s · {summary}");
        EditorSceneManager.OpenScene(GAME);   // 원본 씬으로 (저장 안 함)
    }

    /// <summary>조건 적용 — 열린 씬(복사본으로 저장할 것)만 바꾼다.</summary>
    static void Apply(string cond, out string summary)
    {
        int shadowOff = 0, normalOff = 0, casters = 0;
        if (cond == "B" || cond == "C")
        {
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light2D>(FindObjectsInactive.Include))
            {
                var so = new SerializedObject(l);
                if (so.FindProperty("m_ShadowsEnabled").boolValue) shadowOff++;
                so.FindProperty("m_ShadowsEnabled").boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            foreach (var sc in UnityEngine.Object.FindObjectsByType<ShadowCaster2D>(FindObjectsInactive.Include)) { sc.enabled = false; casters++; }
        }
        if (cond == "C")
        {
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light2D>(FindObjectsInactive.Include))
            {
                var so = new SerializedObject(l);
                if (so.FindProperty("m_NormalMapQuality").intValue != (int)Light2D.NormalMapQuality.Disabled) normalOff++;
                so.FindProperty("m_NormalMapQuality").intValue = (int)Light2D.NormalMapQuality.Disabled;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
        summary = $"그림자 끈 조명 {shadowOff} · 끈 캐스터 {casters} · 노멀 맵 끈 조명 {normalOff}";
    }
}
