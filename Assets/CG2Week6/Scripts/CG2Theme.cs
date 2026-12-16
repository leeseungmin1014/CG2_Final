using UnityEngine;

/// <summary>
/// 6주차 패키지 대체용 최소 버전.
/// 6주차 패키지 파일이 없어 8주차 코드가 참조하는 이름(CG2Theme.applySceneTone)만 맞춘다.
/// 씬 톤을 덮어쓰는 기능은 넣지 않았다 (8주차 1-2가 어차피 끄는 값).
/// </summary>
public class CG2Theme : MonoBehaviour
{
    public bool applySceneTone = false;
}
