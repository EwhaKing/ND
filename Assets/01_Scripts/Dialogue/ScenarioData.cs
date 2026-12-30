using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ScenarioData
///
/// 담당:
/// - 비주얼 노벨식 대화/연출 진행 순서를 ScriptableObject 데이터로 관리
/// - 하나의 시나리오 안에 Dialogue, Wait, StandingShow, StandingHide, Choice 등의 Step을 순서대로 저장
/// - 선택지 선택 이후 짧은 반응 대사, 스탠딩 변경, 대기 시간 같은 ReactionStep을 구성
///
/// 사용 위치:
/// - Unity 에디터에서 ScenarioData 에셋으로 생성하여 사용
/// - 각 챕터나 장면의 대화 흐름, 선택지, 스탠딩 연출 순서를 데이터로 관리할 때 사용
///
/// 연결:
/// - ScenarioRunner가 이 데이터를 읽어 실제 대화와 연출을 실행
/// - DialogueDatabase의 dialogueId와 연결되어 실제 대사 내용을 불러옴
/// - ChoiceController는 ChoiceData를 받아 선택지 버튼을 생성
/// - StandingController는 StandStep 또는 ReactionStep의 스프라이트 정보를 받아 스탠딩을 제어
///
/// TODO:
/// - Narration / CG / Command 타입 Step 추가 검토
/// - 선택지 결과가 ChapterManager, GameFlagManager에 전달되도록 확장
/// - 씬 이동 대신 GameState 전환 방식으로 LoadScene 로직 개선 검토
/// - 구글 스프레드시트 기반 시나리오 데이터와 현재 ScriptableObject 구조의 역할 분리 필요
/// 
/// </summary>


/// <summary>
/// 시나리오에서 실행할 Step의 종류를 정의
/// Dialogue는 대화 출력, Wait는 대기, StandingShow/Hide는 스탠딩 제어, Choice는 플레이어 선택지 출력을 의미
/// </summary>
public enum ScenarioStepType
{
    Dialogue,
    Wait,
    StandingShow,
    StandingHide,
    Choice,
    CGShow,
    CGHide,
    Fade,
    Animation,
    BackgroundChange,
    Shake,
    Sound,
    SoundStop,
    Bgm
}

/// <summary>
/// 선택지를 눌렀을 때 실행할 행동 종류를 정의
/// 다음 Step으로 진행, 반응 연출 후 진행, 씬 이동 구분
/// </summary>
public enum ChoiceActionType
{
    NextStep,
    ReactionThenNext,
    LoadScene,
    JumpToStep,
    GoToStep
}

/// <summary>
/// 선택지 선택 직후 실행되는 짧은 반응 Step의 종류를 정의
/// 대화 출력, 스탠딩 변경, 대기 연출을 처리
/// </summary>
public enum ReactionStepType
{
    Dialogue,
    StandingChange,
    Wait
}

/// <summary>
/// 시나리오를 구성하는 하나의 진행 단위
/// Step 타입에 따라 대화 ID, 대기 시간, 스탠딩 정보, 선택지 목록 중 필요한 데이터를 사용
/// </summary>
[Serializable]
public class ScenarioStep
{
    public ScenarioStepType stepType;

    [Header("Dialogue")]
    public string dialogueId;

    [Header("Wait")]
    [Min(0f)]
    public float waitSeconds = 1f;

    [Header("Standing")]
    public StandStep[] stands;

    [Header("Choice")]
    public List<ChoiceData> choices = new();

    [Header("CG")]
    public Sprite cgSprite;

    [Header("Fade")]
    public float fadeDuration = 0.5f;
    public float fadeHoldDuration = 1f;

    [Header("Animation")]
    public AnimationClip animClip;
    public bool waitForCompletion = true; //애니메이션이 끝날 때까지 대사/다음 연출을 멈출지 여부
    public float animwaitSeconds = 0.2f;      // 재생 완료 후 화면을 유지하며 멈춰있을 대기 시간
    public float animfadeDuration = 0f;     // 암전(FadeOut)에 걸리는 시간


    [Header("Shake")]
    public float shakeDuration = 0.4f;   // 흔들리는 시간(초)
    public float shakeStrength = 12f;    // 흔들림 세기(픽셀)
    public bool waitForShake = false;    // true면 흔들림이 끝날 때까지 다음 대사를 기다림

    [Header("Sound")]
    public AudioClip soundClip;
    public AudioClip bgmClip;
    public float soundVolume = 1f;
    public bool soundLoop = false;   // true면 SoundStop까지 계속 반복
}

/// <summary>
/// 선택지 하나의 정보를 담는 데이터
/// 버튼에 표시될 문구와 선택 후 실행할 행동, 반응 Step, 이동할 씬 이름을 관리
/// </summary>
[Serializable]
public class ChoiceData
{
    public string choiceText;

    public ChoiceActionType actionType;

    public List<ReactionStep> reactionSteps =
        new List<ReactionStep>();

    public string targetScene;
    public int targetStepIndex;

    [Tooltip("actionType = GoToStep 일 때 이동할 진행 단계")]
    public GameFlowStep targetFlowStep;   
}

/// <summary>
/// 스탠딩 캐릭터 출력에 필요한 정보를 담는 데이터
/// speaker 이름과 연결되는 standName을 관리
/// </summary>
[Serializable]
public class StandStep
{
    public string standName;

}

/// <summary>
/// 선택지 선택 직후 실행되는 짧은 반응 연출 데이터
/// 대화, 스탠딩 변경, 대기 시간 중 하나를 실행 가능
/// </summary>
[Serializable]
public class ReactionStep
{
    public ReactionStepType stepType;

    [Header("Dialogue")]
    public string dialogueId;

    [Header("Standing")]
    public string standName;
    //public Sprite standingSprite;

    [Header("Wait")]
    [Min(0f)]
    public float waitSeconds = 0.5f;
}

[CreateAssetMenu(
    fileName = "ScenarioData",
    menuName = "Scenario/Scenario Data"
)]
public class ScenarioData : ScriptableObject
{
    public string scenarioId;

    public List<ScenarioStep> steps = new();
}
