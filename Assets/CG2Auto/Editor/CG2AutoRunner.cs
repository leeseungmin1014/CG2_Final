using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 수업 메뉴(CG2 Lab ...)를 배치 모드에서 순서대로 실행하는 도우미.
/// 사용: Unity -batchmode -executeMethod CG2AutoRunner.Run -cg2steps 파일경로
/// 파일의 한 줄 = 메뉴 경로의 앞부분. "#"으로 시작하면 주석. "!scene 경로" = 씬 열기.
/// </summary>
public static class CG2AutoRunner
{
    public static void Run()
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-cg2steps");
        string file = i >= 0 ? args[i + 1] : "cg2steps.txt";
        var items = TypeCache.GetMethodsWithAttribute<MenuItem>()
            .SelectMany(m => m.GetCustomAttributes<MenuItem>().Where(a => !a.validate).Select(a => (m, a.menuItem)))
            .ToList();

        foreach (var raw in File.ReadAllLines(file))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#")) continue;
            if (line.StartsWith("!scene "))
            {
                EditorSceneManager.OpenScene(line.Substring(7).Trim());
                Debug.Log($"[AUTO] 씬 열기 {line.Substring(7)}");
                continue;
            }
            var hit = items.Where(x => x.menuItem.StartsWith(line)).ToList();
            if (hit.Count != 1)
            {
                Debug.LogError($"[AUTO] 메뉴 {hit.Count}개 일치: {line} → {string.Join(" | ", hit.Select(h => h.menuItem))}");
                if (hit.Count == 0) continue;
            }
            var (method, path) = hit[0];
            Debug.Log($"[AUTO] 실행 ▶ {path}");
            try { method.Invoke(null, null); }
            catch (Exception e) { Debug.LogError($"[AUTO] 실패 {path}: {e.InnerException ?? e}"); }
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveOpenScenes();
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("[AUTO] 끝");
    }

    /// <summary>메뉴 목록만 찍는다.</summary>
    public static void List()
    {
        foreach (var x in TypeCache.GetMethodsWithAttribute<MenuItem>()
                     .SelectMany(m => m.GetCustomAttributes<MenuItem>().Where(a => !a.validate))
                     .Select(a => a.menuItem).Where(p => p.StartsWith("CG2")).OrderBy(p => p))
            Debug.Log("[MENU] " + x);
    }
}
