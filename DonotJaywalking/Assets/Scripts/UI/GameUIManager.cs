using System.Collections;
using TMPro;
using UnityEngine;
using DoNotJaywalking.Core;
using DoNotJaywalking.Player;

namespace DoNotJaywalking.UI
{
    /// <summary>
    /// 타이틀, 플레이 중 점수(HUD), 게임오버 화면 전환과 버튼 이벤트를 처리합니다.
    /// </summary>
    public class GameUIManager : MonoBehaviour
    {
        [Header("Panels")]
        [SerializeField] private GameObject titlePanel;
        [SerializeField] private GameObject hudPanel;
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private GameObject gameOverPanel;

        [Header("HUD Texts")]
        [SerializeField] private TMP_Text scoreText;
        [SerializeField] private TMP_Text bestScoreText;
        [SerializeField] private TMP_Text wantedText;
        [SerializeField] private TMP_Text coinText;
        [SerializeField] private TMP_Text dashText;
        [SerializeField] private TMP_Text feverText;
        [SerializeField] private TMP_Text comboText;
        [SerializeField] private TMP_Text alertText;
        [SerializeField] private float alertDuration = 1.2f;
        [SerializeField] private float alertFloatDistance = 55f;

        [Header("References")]
        [SerializeField] private PlayerController player;

        [Header("Game Over Texts")]
        [SerializeField] private TMP_Text finalScoreText;
        [SerializeField] private TMP_Text deathReasonText;

        private Coroutine alertCoroutine;
        private Coroutine comboCoroutine;
        private Vector2 alertBasePos;
        private Vector3 alertBaseScale = Vector3.one;
        private bool alertBaseCached;
        private Vector3 comboBaseScale = Vector3.one;
        private bool comboBaseCached;

        private void OnEnable()
        {
            if (GameManager.Instance != null)
            {
                Subscribe();
            }
        }

        private void Start()
        {
            if (alertText != null)
            {
                CacheAlertBaseTransform();
                alertText.gameObject.SetActive(false);
            }
            if (feverText != null) feverText.gameObject.SetActive(false);
            if (comboText != null)
            {
                CacheComboBaseTransform();
                comboText.gameObject.SetActive(false);
            }

            if (player == null)
            {
                player = FindFirstObjectByType<PlayerController>();
            }

            if (GameManager.Instance != null)
            {
                Subscribe();
                HandleStateChanged(GameManager.Instance.State);
                HandleScoreChanged(GameManager.Instance.Score, GameManager.Instance.BestScore);
                HandleCoinsChanged(GameManager.Instance.Coins);
            }

            if (WantedManager.Instance != null)
            {
                HandleWantedChanged(WantedManager.Instance.WantedLevel, WantedManager.Instance.MaxWantedLevel);
            }
        }

        private void OnDisable()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnStateChanged -= HandleStateChanged;
                GameManager.Instance.OnScoreChanged -= HandleScoreChanged;
                GameManager.Instance.OnCoinsChanged -= HandleCoinsChanged;
                GameManager.Instance.OnAlertMessage -= HandleAlertMessage;
                GameManager.Instance.OnGameOver -= HandleGameOver;
            }

            if (WantedManager.Instance != null)
            {
                WantedManager.Instance.OnWantedChanged -= HandleWantedChanged;
                WantedManager.Instance.OnAlertMessage -= HandleAlertMessage;
            }

            if (player != null)
            {
                player.OnDashCooldownChanged -= HandleDashCooldownChanged;
                player.OnFeverTimeChanged -= HandleFeverTimeChanged;
                player.OnNearMissCombo -= HandleNearMissCombo;
            }
        }

        private void Subscribe()
        {
            GameManager.Instance.OnStateChanged -= HandleStateChanged;
            GameManager.Instance.OnScoreChanged -= HandleScoreChanged;
            GameManager.Instance.OnCoinsChanged -= HandleCoinsChanged;
            GameManager.Instance.OnAlertMessage -= HandleAlertMessage;
            GameManager.Instance.OnGameOver -= HandleGameOver;

            GameManager.Instance.OnStateChanged += HandleStateChanged;
            GameManager.Instance.OnScoreChanged += HandleScoreChanged;
            GameManager.Instance.OnCoinsChanged += HandleCoinsChanged;
            GameManager.Instance.OnAlertMessage += HandleAlertMessage;
            GameManager.Instance.OnGameOver += HandleGameOver;

            if (WantedManager.Instance != null)
            {
                WantedManager.Instance.OnWantedChanged -= HandleWantedChanged;
                WantedManager.Instance.OnAlertMessage -= HandleAlertMessage;

                WantedManager.Instance.OnWantedChanged += HandleWantedChanged;
                WantedManager.Instance.OnAlertMessage += HandleAlertMessage;
            }

            if (player != null)
            {
                player.OnDashCooldownChanged -= HandleDashCooldownChanged;
                player.OnFeverTimeChanged -= HandleFeverTimeChanged;
                player.OnNearMissCombo -= HandleNearMissCombo;

                player.OnDashCooldownChanged += HandleDashCooldownChanged;
                player.OnFeverTimeChanged += HandleFeverTimeChanged;
                player.OnNearMissCombo += HandleNearMissCombo;
            }
        }

        private void HandleStateChanged(GameState state)
        {
            if (titlePanel != null) titlePanel.SetActive(state == GameState.Ready);
            if (hudPanel != null) hudPanel.SetActive(state == GameState.Playing || state == GameState.Paused);
            if (pausePanel != null) pausePanel.SetActive(state == GameState.Paused);
            if (gameOverPanel != null) gameOverPanel.SetActive(state == GameState.GameOver);
        }

        private void HandleScoreChanged(int score, int bestScore)
        {
            if (scoreText != null) scoreText.text = $"SCORE : {score}";
            if (bestScoreText != null) bestScoreText.text = $"BEST : {bestScore}";
        }

        private void HandleCoinsChanged(int coins)
        {
            if (coinText != null) coinText.text = $"코인 : {coins}";
        }

        private void HandleDashCooldownChanged(float remaining, float total)
        {
            if (dashText == null) return;

            if (remaining <= 0.01f)
            {
                dashText.text = "대시 [Space] : 준비!";
                dashText.color = new Color(0.35f, 1f, 0.55f);
            }
            else
            {
                dashText.text = $"대시 : {remaining:0.0}s";
                dashText.color = new Color(0.75f, 0.75f, 0.75f);
            }
        }

        private void HandleFeverTimeChanged(float remaining)
        {
            if (feverText == null) return;

            bool active = remaining > 0.01f;
            feverText.gameObject.SetActive(active);
            if (active)
            {
                feverText.text = $"피버 무적! {remaining:0.0}s";
                feverText.color = new Color(1f, 0.85f, 0.1f);
            }
        }

        private void CacheComboBaseTransform()
        {
            if (comboBaseCached || comboText == null) return;
            comboBaseScale = comboText.rectTransform.localScale;
            comboBaseCached = true;
        }

        private void HandleNearMissCombo(int combo, int bonus, float windowDuration)
        {
            Color comboColor = new Color(0.3f, 0.9f, 1f);

            // 전용 ComboText가 아직 연결되지 않았다면 기존 AlertText로 안전하게 폴백
            if (comboText == null)
            {
                HandleAlertMessage($"아슬아슬 회피! x{combo} (+{bonus}점)", comboColor);
                return;
            }

            // 기존 콤보 페이드아웃 코루틴을 즉시 지우고 새 배수·5초 타이머로 갱신
            if (comboCoroutine != null)
                StopCoroutine(comboCoroutine);

            comboCoroutine = StartCoroutine(ShowComboRoutine(combo, bonus, windowDuration, comboColor));
        }

        private IEnumerator ShowComboRoutine(int combo, int bonus, float duration, Color baseColor)
        {
            CacheComboBaseTransform();

            RectTransform rect = comboText.rectTransform;
            comboText.text = $"아슬아슬 COMBO x{combo} (+{bonus}점)";
            baseColor.a = 1f;
            comboText.color = baseColor;
            comboText.gameObject.SetActive(true);

            float elapsed = 0f;
            float totalDuration = Mathf.Max(0.5f, duration);

            while (elapsed < totalDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / totalDuration);

                // 콤보 갱신 순간 팡! 튀어오르는 팝 연출 (0.2초)
                if (elapsed < 0.1f)
                {
                    rect.localScale = comboBaseScale * Mathf.Lerp(0.85f, 1.2f, elapsed / 0.1f);
                }
                else if (elapsed < 0.22f)
                {
                    rect.localScale = comboBaseScale * Mathf.Lerp(1.2f, 1.0f, (elapsed - 0.1f) / 0.12f);
                }
                else
                {
                    rect.localScale = comboBaseScale;
                }

                // 5초(콤보 유지 시간)에 맞춰 서서히 투명해지며 남은 시간을 직관적으로 표시
                Color faded = baseColor;
                faded.a = Mathf.Lerp(1f, 0f, t);
                comboText.color = faded;

                yield return null;
            }

            rect.localScale = comboBaseScale;
            comboText.gameObject.SetActive(false);
            comboCoroutine = null;
        }

        private void HandleWantedChanged(int level, int maxLevel)
        {
            if (wantedText == null) return;

            wantedText.text = $"수배 : {level} / {maxLevel}";
            if (level >= 4)
                wantedText.color = new Color(1f, 0.25f, 0.25f);
            else if (level >= 1)
                wantedText.color = new Color(1f, 0.78f, 0.2f);
            else
                wantedText.color = Color.white;
        }

        private void HandleAlertMessage(string message, Color color)
        {
            if (alertText == null) return;

            if (alertCoroutine != null)
                StopCoroutine(alertCoroutine);

            alertCoroutine = StartCoroutine(ShowAlertRoutine(message, color));
        }

        private void CacheAlertBaseTransform()
        {
            if (alertBaseCached || alertText == null) return;
            alertBasePos = alertText.rectTransform.anchoredPosition;
            alertBaseScale = alertText.rectTransform.localScale;
            alertBaseCached = true;
        }

        private IEnumerator ShowAlertRoutine(string message, Color color)
        {
            CacheAlertBaseTransform();

            RectTransform rect = alertText.rectTransform;
            rect.anchoredPosition = alertBasePos;
            rect.localScale = alertBaseScale;

            alertText.text = message;
            color.a = 1f;
            alertText.color = color;
            alertText.gameObject.SetActive(true);

            float elapsed = 0f;
            float duration = Mathf.Max(0.2f, alertDuration);

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);

                // 부드럽게 위로 떠오르는 연출 (Ease-Out)
                float easeOut = 1f - (1f - t) * (1f - t);
                rect.anchoredPosition = alertBasePos + Vector2.up * (alertFloatDistance * easeOut);

                // 등장 직후 살짝 커졌다 원래 크기로 돌아오는 팝 효과
                if (t < 0.15f)
                {
                    float pop = Mathf.Lerp(0.85f, 1.12f, t / 0.15f);
                    rect.localScale = alertBaseScale * pop;
                }
                else if (t < 0.3f)
                {
                    float settle = Mathf.Lerp(1.12f, 1.0f, (t - 0.15f) / 0.15f);
                    rect.localScale = alertBaseScale * settle;
                }
                else
                {
                    rect.localScale = alertBaseScale;
                }

                // 후반부(45% 이후)부터 자연스럽게 페이드 아웃
                if (t > 0.45f)
                {
                    float fadeT = (t - 0.45f) / 0.55f;
                    Color faded = color;
                    faded.a = Mathf.Lerp(1f, 0f, fadeT);
                    alertText.color = faded;
                }

                yield return null;
            }

            rect.anchoredPosition = alertBasePos;
            rect.localScale = alertBaseScale;
            alertText.gameObject.SetActive(false);
            alertCoroutine = null;
        }

        private void HandleGameOver(string reason)
        {
            if (finalScoreText != null && GameManager.Instance != null)
                finalScoreText.text = $"SCORE : {GameManager.Instance.Score}\nBEST : {GameManager.Instance.BestScore}";

            if (deathReasonText != null)
                deathReasonText.text = $"사인 : {reason}";
        }

        public void OnClickStartButton()
        {
            GameManager.Instance?.StartGame();
        }

        public void OnClickResumeButton()
        {
            GameManager.Instance?.TogglePause();
        }

        public void OnClickRestartButton()
        {
            GameManager.Instance?.RestartGame();
        }

        public void OnClickMuteButton()
        {
            SoundManager.Instance?.ToggleMute();
        }

        public void OnClickQuitButton()
        {
            GameManager.Instance?.QuitGame();
        }
    }
}
