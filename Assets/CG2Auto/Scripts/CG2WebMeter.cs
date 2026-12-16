using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using Unity.Profiling;
using UnityEngine;

/// <summary>
/// 기말보고서 Web 빌드 측정기 (빌드 스크립트가 측정 빌드에만 씬에 넣는다).
///   같은 장면 30초 — 시작 3초는 버린다(로딩 직후 흔들림).
///   10초 · 20초에 적 10마리를 한꺼번에 죽여 폭발이 겹치는 구간을 만든다(측정 #5 · #6과 같은 방식).
///   측정 중 플레이어 체력을 채우고 레벨업 창이 시간을 멈추지 못하게 한다 — 세 조건이 같은 장면을 보도록.
/// 결과: 화면 왼쪽 위 글자 + 브라우저 window.cg2Result (JSON) + Console "[CG2METER]".
/// </summary>
public class CG2WebMeter : MonoBehaviour
{
    public string condition = "A";
    public float warmup = 3f, duration = 30f;
    public float[] killAt = { 10f, 20f };
    public int killCount = 10;

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern double CG2Now();
    [DllImport("__Internal")] static extern void CG2Report(string json);
#else
    static double CG2Now() => Time.realtimeSinceStartupAsDouble * 1000.0;
    static void CG2Report(string json) { }
#endif

    ProfilerRecorder _gc, _mainThread;
    readonly List<float> _frameMs = new(), _cpuMs = new();
    readonly List<long> _gcBytes = new();
    double _firstFrameMs = -1;
    float _t; int _killIdx; bool _done; string _text = "CG2 측정 준비";
    readonly List<int> _killFrames = new();

    void Awake()
    {
        Random.InitState(12);   // 조건마다 같은 적 스폰 순서
        Application.targetFrameRate = -1;
    }

    void OnEnable()
    {
        _gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
        _mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 15);
    }

    void OnDisable() { _gc.Dispose(); _mainThread.Dispose(); }

    void Update()
    {
        if (_firstFrameMs < 0) _firstFrameMs = CG2Now();
        if (_done) return;
        KeepSceneRunning();
        _t += Time.unscaledDeltaTime;
        if (_t < warmup) { _text = $"CG2 측정 {condition} · 준비 {warmup - _t:0.0}s"; return; }

        float t = _t - warmup;
        if (_killIdx < killAt.Length && t >= killAt[_killIdx]) { KillMany(); _killIdx++; }

        _frameMs.Add(Time.unscaledDeltaTime * 1000f);
        _cpuMs.Add(_mainThread.Valid ? _mainThread.LastValue * 1e-6f : -1f);
        _gcBytes.Add(_gc.Valid ? _gc.LastValue : -1);
        _text = $"CG2 측정 {condition} · {t:0.0}/{duration:0}s";
        if (t >= duration) Finish();
    }

    void KeepSceneRunning()
    {
        var gm = GameManager.Instance;
        if (gm != null && gm.IsGameOver) return;
        if (Time.timeScale == 0f) Time.timeScale = 1f;      // 레벨업 창이 멈추지 못하게
        var p = GameObject.FindWithTag("Player");
        var h = p ? p.GetComponent<Health>() : null;
        if (h != null && !h.IsDead) h.Heal(h.MaxHp);
    }

    void KillMany()
    {
        int n = 0;
        foreach (var e in GameObject.FindGameObjectsWithTag("Enemy"))
        {
            var h = e.GetComponent<Health>();
            if (h == null || h.IsDead || !e.activeInHierarchy) continue;
            h.TakeDamage(h.MaxHp * 10f);
            if (++n >= killCount) break;
        }
        _killFrames.Add(_frameMs.Count);
        Debug.Log($"[CG2METER] {_t - warmup:0.0}s 적 {n}마리 동시 사망 → 폭발 {n}개");
    }

    void Finish()
    {
        _done = true;
        var sorted = new List<float>(_frameMs); sorted.Sort();
        float sum = 0; foreach (var f in _frameMs) sum += f;
        float avg = sum / _frameMs.Count;
        int worstIdx = _frameMs.IndexOf(sorted[^1]);
        float cpuSum = 0; int cpuN = 0; float cpuMax = 0;
        foreach (var c in _cpuMs) if (c >= 0) { cpuSum += c; cpuN++; cpuMax = Mathf.Max(cpuMax, c); }
        long gcSum = 0, gcMax = 0; int gcN = 0;
        foreach (var g in _gcBytes) if (g >= 0) { gcSum += g; gcN++; gcMax = System.Math.Max(gcMax, g); }
        // 폭발 프레임 근처(±3프레임)에서 가장 느린 프레임
        float burstWorst = 0; long burstGc = 0;
        foreach (var k in _killFrames)
            for (int i = Mathf.Max(0, k - 1); i < Mathf.Min(_frameMs.Count, k + 4); i++)
                if (_frameMs[i] > burstWorst) { burstWorst = _frameMs[i]; burstGc = _gcBytes[i]; }

        var sb = new StringBuilder("{");
        sb.Append($"\"condition\":\"{condition}\",");
        sb.Append($"\"frames\":{_frameMs.Count},");
        sb.Append($"\"avgFrameMs\":{avg:0.00},\"avgFps\":{1000f / avg:0.0},");
        sb.Append($"\"p50FrameMs\":{sorted[sorted.Count / 2]:0.00},\"p99FrameMs\":{sorted[(int)(sorted.Count * 0.99f)]:0.00},");
        sb.Append($"\"maxFrameMs\":{sorted[^1]:0.00},\"maxFrameGcBytes\":{_gcBytes[worstIdx]},");
        sb.Append($"\"burstMaxFrameMs\":{burstWorst:0.00},\"burstFrameGcBytes\":{burstGc},");
        sb.Append($"\"avgCpuMs\":{(cpuN > 0 ? cpuSum / cpuN : -1):0.00},\"maxCpuMs\":{cpuMax:0.00},");
        sb.Append($"\"avgGcBytesPerFrame\":{(gcN > 0 ? gcSum / gcN : -1)},\"maxGcBytes\":{gcMax},");
        sb.Append($"\"firstFrameMs\":{_firstFrameMs:0},");
        sb.Append($"\"screen\":\"{Screen.width}x{Screen.height}\"");
        sb.Append("}");
        string json = sb.ToString();
        Debug.Log("[CG2METER] " + json);
        CG2Report(json);
        _text = $"CG2 측정 {condition} 끝\n평균 {avg:0.00} ms ({1000f / avg:0.0} fps) · 최대 {sorted[^1]:0.0} ms · 폭발 구간 최대 {burstWorst:0.0} ms";
    }

    void OnGUI()
    {
        GUI.color = Color.yellow;
        GUI.Label(new Rect(10, 10, 900, 60), _text);
    }
}
