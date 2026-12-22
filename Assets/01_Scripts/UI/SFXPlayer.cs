using UnityEngine;

// Audio 프리팹 안의 SFXPlayer 오브젝트에 붙이기
public class SFXPlayer : MonoBehaviour
{
    public static SFXPlayer Instance { get; private set; }

    [SerializeField] AudioClip itemGetClip; // 아이템 획득 효과음

    AudioSource source;

    void Awake()
    {
        Instance = this;
        source = GetComponent<AudioSource>();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void PlayItemGet()
    {
        if (itemGetClip != null)
            source.PlayOneShot(itemGetClip);
    }
}