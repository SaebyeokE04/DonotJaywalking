using UnityEngine;

namespace DoNotJaywalking.Core
{
    /// <summary>
    /// BGM과 각종 효과음(SFX)을 중앙에서 재생·관리하는 사운드 매니저입니다.
    /// 클립이 아직 연결되지 않은 슬롯은 안전하게 무시되므로, 나중에 무료 사운드 파일만
    /// 인스펙터에 드래그해서 넣으면 즉시 소리가 재생됩니다.
    /// </summary>
    public class SoundManager : MonoBehaviour
    {
        public static SoundManager Instance { get; private set; }

        [Header("Volume Settings")]
        [SerializeField, Range(0f, 1f)] private float bgmVolume = 0.35f;
        [SerializeField, Range(0f, 1f)] private float sfxVolume = 0.85f;

        [Header("BGM")]
        [SerializeField] private AudioClip bgmClip;

        [Header("Player SFX")]
        [SerializeField] private AudioClip hopClip;
        [SerializeField] private AudioClip dashClip;

        [Header("Gameplay SFX")]
        [SerializeField] private AudioClip coinClip;
        [SerializeField] private AudioClip feverStartClip;
        [SerializeField] private AudioClip feverSmashClip;
        [SerializeField] private AudioClip nearMissClip;
        [SerializeField] private AudioClip jaywalkSirenClip;
        [SerializeField] private AudioClip cleanCrossClip;
        [SerializeField] private AudioClip trainWarningClip;
        [SerializeField] private AudioClip gameOverClip;

        private AudioSource bgmSource;
        private AudioSource sfxSource;
        private bool isMuted;

        public bool IsMuted => isMuted;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;

            bgmSource = gameObject.AddComponent<AudioSource>();
            bgmSource.loop = true;
            bgmSource.playOnAwake = false;
            bgmSource.volume = bgmVolume;

            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.loop = false;
            sfxSource.playOnAwake = false;
            sfxSource.volume = sfxVolume;
        }

        private void Start()
        {
            if (bgmClip != null)
            {
                bgmSource.clip = bgmClip;
                bgmSource.Play();
            }
        }

        public void ToggleMute()
        {
            isMuted = !isMuted;
            bgmSource.mute = isMuted;
            sfxSource.mute = isMuted;
        }

        public void PlayHop() => PlaySfx(hopClip, pitchVariation: 0.06f);
        public void PlayDash() => PlaySfx(dashClip, pitchVariation: 0.04f);
        public void PlayCoin() => PlaySfx(coinClip, pitchVariation: 0.05f);
        public void PlayFeverStart() => PlaySfx(feverStartClip);
        public void PlayFeverSmash() => PlaySfx(feverSmashClip, pitchVariation: 0.08f);
        public void PlayNearMiss() => PlaySfx(nearMissClip, pitchVariation: 0.05f);
        public void PlayJaywalk() => PlaySfx(jaywalkSirenClip);
        public void PlayCleanCross() => PlaySfx(cleanCrossClip);
        public void PlayTrainWarning() => PlaySfx(trainWarningClip);
        public void PlayGameOver() => PlaySfx(gameOverClip);

        private void PlaySfx(AudioClip clip, float pitchVariation = 0f)
        {
            if (clip == null || isMuted || sfxSource == null) return;

            sfxSource.pitch = pitchVariation > 0f
                ? Random.Range(1f - pitchVariation, 1f + pitchVariation)
                : 1f;

            sfxSource.PlayOneShot(clip, sfxVolume);
        }
    }
}
