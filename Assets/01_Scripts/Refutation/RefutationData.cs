using System;
using System.Collections.Generic;
using UnityEngine;

public enum RefutationStepType
{
    Fade,
    StandingShow,
    DialogueGroup,
    RefutationGame,
    CGShow,
    MiniGame
}

[Serializable]
public class RefutationStep
{
    public RefutationStepType stepType;

    [Header("Fade 옵션")]
    public float fadeDuration = 0.5f;

    [Header("Standing 옵션")]
    public StandStep[] stands;

    [Header("Dialogue Group ID")]
    public string dialogueGroupId;

    [Header("Refutation (증언 ID 목록)")]
    public List<string> testimonyIds = new();

    [Header("CG Sprite")]
    public Sprite cgSprite;
}

[CreateAssetMenu(fileName = "NewRefutationData", menuName = "Refutation/Refutation Data")]
public class RefutationData : ScriptableObject
{
    public string stageId;

    [Header("1. 통합 대화 및 논파 CSV")]
    public TextAsset refutationCsv;   
    public TextAsset customWrongCsv; 

    [Header("2. 연출 순서 조립")]
    public List<RefutationStep> steps = new();

    [Header("3. 논파 실패 처리")]
    [Tooltip("목숨을 모두 잃었을 때 실행할 연출 순서 (모든 논파 공통)\n비워두면 연출 없이 바로 재도전\nRefutationGame 단계는 여기서 무시됨")]
    public List<RefutationStep> failSteps = new();
}