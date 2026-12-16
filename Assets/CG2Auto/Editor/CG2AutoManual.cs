using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 슬라이드에서 "(직접)"으로 표시된 손 작업을 슬라이드 값 그대로 코드로 옮긴 것.
/// 메뉴 "CG2 Auto/..." — CG2AutoRunner가 순서대로 부른다.
/// </summary>
public static class CG2AutoManual
{
    // ───────────── 6주차 대체 (패키지 없음): Linear · 배경/캐릭터 전역 조명 분리 · 테마 오브젝트
    [MenuItem("CG2 Auto/6주차 대체 — Linear · 전역 조명 분리")]
    public static void Week6()
    {
        PlayerSettings.colorSpace = ColorSpace.Linear;

        int entity = SortingLayer.NameToID("Entity");
        var ground = Object.FindObjectsByType<Light2D>().FirstOrDefault(l => l.name == "Global Light 2D");
        if (ground == null)
        {
            ground = new GameObject("Global Light 2D").AddComponent<Light2D>();
            ground.lightType = Light2D.LightType.Global;
        }
        SetLayers(ground, SortingLayer.layers.Where(l => l.id != entity).Select(l => l.id).ToArray());
        ground.intensity = 0.5f;

        var ent = Object.FindObjectsByType<Light2D>().FirstOrDefault(l => l.name == "CG2 Entity Light");
        if (ent == null)
        {
            ent = new GameObject("CG2 Entity Light").AddComponent<Light2D>();
            ent.lightType = Light2D.LightType.Global;
        }
        SetLayers(ent, new[] { entity });
        ent.intensity = 0.5f;

        if (Object.FindAnyObjectByType<CG2Theme>() == null)
            new GameObject("CG2 Theme").AddComponent<CG2Theme>().applySceneTone = true;
        Debug.Log("[AUTO] 6주차 대체 — Linear · Global Light 2D(배경) · CG2 Entity Light(캐릭터)");
    }

    static void SetLayers(Light2D l, int[] ids)
    {
        var so = new SerializedObject(l);
        var p = so.FindProperty("m_ApplyToSortingLayers");
        p.arraySize = ids.Length;
        for (int i = 0; i < ids.Length; i++) p.GetArrayElementAtIndex(i).intValue = ids[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ───────────── 7주차 (직접): 3-1 플레이어 Sprite Editor 연결 · 4-2 Test Light 값
    [MenuItem("CG2 Auto/7주차 3-1 플레이어 노멀 맵 연결")]
    public static void Week7LinkPlayer()
    {
        var t = Week7Make.GameTargets().First(x => x.role == "플레이어");
        Week7Lab.Link(t.png, NormalMapGen.NormalPathFor(t.png));
        Debug.Log("[AUTO] 플레이어 _NormalMap 연결 " + t.png);
    }

    [MenuItem("CG2 Auto/7주차 4-2 Test Light 값")]
    public static void Week7TestLight()
    {
        var l = Object.FindObjectsByType<Light2D>().FirstOrDefault(x => x.name == Week7Light.TEST);
        if (l == null) { Debug.LogError("[AUTO] Test Light 없음"); return; }
        l.pointLightOuterRadius = 4f;
        l.intensity = 1.5f;
        Week7Common.SetNormalMap(l, Light2D.NormalMapQuality.Accurate, 1f);
        EditorUtility.SetDirty(l);
    }

    // ───────────── 8주차 (직접)
    [MenuItem("CG2 Auto/8주차 1-3 환경광 값")]
    public static void Week8Ambient()
    {
        var g = Week8Common.Named(Week8Common.GROUND_LIGHT);
        var e = Week8Common.Named(Week8Common.ENTITY_LIGHT);
        g.intensity = 0.06f; g.color = new Color(0.45f, 0.55f, 1.0f);
        e.intensity = 0.15f;
        EditorUtility.SetDirty(g); EditorUtility.SetDirty(e);
    }

    [MenuItem("CG2 Auto/8주차 2-1 횃불 값")]
    public static void Week8Torch()
    {
        var t = Week8Common.FindTorch();
        t.name = Week8Common.TORCH;
        t.color = new Color(1f, 0.67f, 0.35f);
        t.intensity = 2.5f;
        t.pointLightOuterRadius = 9f;
        t.falloffIntensity = 0.15f;
        t.transform.position = new Vector3(-5f, 0f, 0f);
        Week7Common.SetNormalMap(t, Light2D.NormalMapQuality.Accurate, 1f);
        EditorUtility.SetDirty(t);
    }

    [MenuItem("CG2 Auto/8주차 3 Shadow Caster 2D")]
    public static void Week8ShadowCaster()
    {
        var go = GameObject.Find("Tilemap_Wall");
        var comp = go.GetComponent<CompositeCollider2D>();
        var sc = go.GetComponent<ShadowCaster2D>() ?? go.AddComponent<ShadowCaster2D>();
        sc.castingOption = ShadowCaster2D.ShadowCastingOptions.CastShadow;
        var so = new SerializedObject(sc);
        // castingSource는 이 버전에서 internal → 직렬화 속성으로 (Inspector의 Casting Source 칸)
        var srcEnum = typeof(ShadowCaster2D).GetNestedType("ShadowCastingSources", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
        var srcProp = so.FindProperty("m_ShadowCastingSource");
        if (srcEnum != null && srcProp != null) srcProp.intValue = (int)System.Enum.Parse(srcEnum, "ShapeProvider");
        var it = so.GetIterator(); var names = new System.Text.StringBuilder();
        while (it.NextVisible(true)) names.Append(it.name).Append(' ');
        Debug.Log("[AUTO] ShadowCaster2D 속성: " + names);
        so.FindProperty("m_ShadowShape2DComponent").objectReferenceValue = comp;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(sc);
        Debug.Log($"[AUTO] Shadow Caster 2D · source {comp} · shapes {(comp ? comp.shapeCount : -1)}");
    }

    // ───────────── 정답 메뉴의 확인 창은 배치 모드에서 '취소'로 끝난다 → 같은 동작을 직접 한다
    static void SwapCode(string target, string answer, string backupDir)
    {
        System.IO.Directory.CreateDirectory(backupDir);
        var bak = $"{backupDir}/{System.IO.Path.GetFileName(target)}.bytes";
        if (!System.IO.File.Exists(bak)) System.IO.File.Copy(target, bak);
        System.IO.File.WriteAllText(target, System.IO.File.ReadAllText(answer));
    }

    [MenuItem("CG2 Auto/11주차 EnemyAI · Health 코드")]
    public static void Week11Code()
    {
        SwapCode(Week11Common.ENEMY_AI, Week11Common.ROOT + "/Editor/Answers/EnemyAI.cs.txt", Week11Common.ROOT + "/Backup");
        SwapCode(Week11Common.HEALTH, Week11Common.ROOT + "/Editor/Answers/Health.cs.txt", Week11Common.ROOT + "/Backup");
        AssetDatabase.Refresh();
        Debug.Log("[AUTO] 11주차 EnemyAI · Health 코드 적용");
    }

    [MenuItem("CG2 Auto/12주차 1단계 마법진 그래프 (링 · 마디 · 맥동)")]
    public static void Week12Circle()
    {
        Week12GraphBuilder.BuildCircle(Week12Common.GRAPH, new Week12GraphBuilder.CircleOptions { stage = Week12GraphBuilder.Stage.Answer });
        AssetDatabase.ImportAsset(Week12Common.GRAPH, ImportAssetOptions.ForceUpdate);
        var mat = AssetDatabase.LoadAssetAtPath<Material>(Week12Common.MATERIAL);
        if (mat != null) { mat.shader = AssetDatabase.LoadAssetAtPath<Shader>(Week12Common.GRAPH); EditorUtility.SetDirty(mat); }
        Debug.Log("[AUTO] SG_MagicCircle — 링 · 마디 · 맥동 노드 연결");
    }

    [MenuItem("CG2 Auto/12주차 3단계 폭발 값")]
    public static void Week12Explosion()
    {
        Week12Lab.EnsureFxMaterials();
        var build = typeof(Week12Lab).GetMethod("BuildSkeleton", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        var root = (GameObject)build.Invoke(null, null);
        Week12Lab.ApplyAnswer(root);
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Week12Common.EXPLOSION));
        PrefabUtility.SaveAsPrefabAsset(root, Week12Common.EXPLOSION);
        Object.DestroyImmediate(root);
        Debug.Log("[AUTO] FX_Explosion — 섬광 · 파편 · 연기 값");
    }

    [MenuItem("CG2 Auto/12주차 4단계 꼬리 · 코드")]
    public static void Week12Code4()
    {
        Week12Code.BackupOnce();
        string ans = Week12Common.ROOT + "/Editor/Answers/";
        System.IO.File.WriteAllText(Week12Common.PROJECTILE, System.IO.File.ReadAllText(ans + "Projectile.cs.txt"));
        System.IO.File.WriteAllText(Week12Common.ENEMY_AI, System.IO.File.ReadAllText(ans + "EnemyAI_4.cs.txt"));
        var proj = PrefabUtility.LoadPrefabContents(Week12Common.PROJECTILE_PREFAB);
        if (proj.GetComponent<TrailRenderer>() == null) { Week12Lab.AddTrail(proj); PrefabUtility.SaveAsPrefabAsset(proj, Week12Common.PROJECTILE_PREFAB); }
        PrefabUtility.UnloadPrefabContents(proj);
        AssetDatabase.Refresh();
        Debug.Log("[AUTO] Trail Renderer · Projectile.cs · EnemyAI.cs (4단계)");
    }

    [MenuItem("CG2 Auto/8주차 3 조명 Shadows 켜기")]
    public static void Week8LightShadows()
    {
        foreach (var l in Week8Common.DirectionalLights())
        {
            var so = new SerializedObject(l);
            so.FindProperty("m_ShadowsEnabled").boolValue = true;
            so.FindProperty("m_ShadowIntensity").floatValue = 1f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
