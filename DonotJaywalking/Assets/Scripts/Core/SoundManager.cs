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

        [Header("Per-SFX Volume (효과음별 개별 볼륨 배율)")]
        [SerializeField, Range(0f, 1f)] private float hopVolume = 0.45f;
        [SerializeField, Range(0f, 1f)] private float dashVolume = 0.75f;
        [SerializeField, Range(0f, 1f)] private float coinVolume = 0.8f;
        [SerializeField, Range(0f, 1f)] private float feverVolume = 0.85f;
        [SerializeField, Range(0f, 1f)] private float nearMissVolume = 0.8f;
        [SerializeField, Range(0f, 1f)] private float sirenVolume = 0.75f;
        [SerializeField, Range(0f, 1f)] private float trainWarningVolume = 0.75f;
        [SerializeField, Range(0f, 1f)] private float gameOverVolume = 0.9f;

        [Header("BGM")]
        [SerializeField] private AudioClip bgmClip;         // 타이틀(대기) BGM (gameplayBgmClip이 비어있으면 플레이 중에도 유지)
        [SerializeField] private AudioClip gameplayBgmClip; // 게임 플레이 중 전용 BGM (비어있으면 bgmClip 그대로 유지)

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
        private bool wasPaused;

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
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnStateChanged -= HandleGameStateChanged;
                GameManager.Instance.OnStateChanged += HandleGameStateChanged;
                HandleGameStateChanged(GameManager.Instance.State);
            }
            else if (bgmClip != null)
            {
                PlayBgm(bgmClip);
            }
        }

        private void OnDisable()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnStateChanged -= HandleGameStateChanged;
            }
        }

        private void HandleGameStateChanged(GameState state)
        {
            switch (state)
            {
                case GameState.Ready:
                    wasPaused = false;
                    PlayBgm(bgmClip);
                    break;

                case GameState.Playing:
                    if (wasPaused)
                    {
                        wasPaused = false;
                        bgmSource.UnPause();
                    }
                    else
                    {
                        AudioClip targetClip = gameplayBgmClip != null ? gameplayBgmClip : bgmClip;
                        PlayBgm(targetClip);
                    }
                    break;

                case GameState.Paused:
                    wasPaused = true;
                    bgmSource.Pause();
                    break;

                case GameState.GameOver:
                    wasPaused = false;
                    bgmSource.Stop();
                    break;
            }
        }

        private void PlayBgm(AudioClip clip)
        {
            if (clip == null)
            {
                bgmSource.Stop();
                return;
            }

            if (bgmSource.clip == clip && bgmSource.isPlaying)
                return;

            bgmSource.clip = clip;
            bgmSource.Play();
        }

        public void ToggleMute()
        {
            isMuted = !isMuted;
            bgmSource.mute = isMuted;
            sfxSource.mute = isMuted;
        }

        public void PlayHop() => PlaySfx(hopClip, hopVolume, pitchVariation: 0.06f);
        public void PlayDash() => PlaySfx(dashClip, dashVolume, pitchVariation: 0.04f);
        public void PlayCoin() => PlaySfx(coinClip, coinVolume, pitchVariation: 0.05f);
        public void PlayFeverStart() => PlaySfx(feverStartClip, feverVolume);
        public void PlayFeverSmash() => PlaySfx(feverSmashClip, feverVolume, pitchVariation: 0.08f);
        public void PlayNearMiss() => PlaySfx(nearMissClip, nearMissVolume, pitchVariation: 0.05f);
        public void PlayJaywalk() => PlaySfx(jaywalkSirenClip, sirenVolume);
        public void PlayCleanCross() => PlaySfx(cleanCrossClip, coinVolume);
        public void PlayTrainWarning() => PlaySfx(trainWarningClip, trainWarningVolume);
        public void PlayGameOver() => PlaySfx(gameOverClip, gameOverVolume);

        private void PlaySfx(AudioClip clip, float clipVolume = 1f, float pitchVariation = 0f)
        {
            if (clip == null || isMuted || sfxSource == null) return;

            sfxSource.pitch = pitchVariation > 0f
                ? Random.Range(1f - pitchVariation, 1f + pitchVariation)
                : 1f;

            sfxSource.PlayOneShot(clip, sfxVolume * clipVolume);
        }
    }
}
