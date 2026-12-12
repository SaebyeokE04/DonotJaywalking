using System.Collections;
using TMPro;
using UnityEngine;
using DoNotJaywalking.Core;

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
        [SerializeField] private GameObject gameOverPanel;

        [Header("HUD Texts")]
        [SerializeField] private TMP_Text scoreText;
        [SerializeField] private TMP_Text bestScoreText;
        [SerializeField] private TMP_Text wantedText;
        [SerializeField] private TMP_Text alertText;
        [SerializeField] private float alertDuration = 1.6f;

        [Header("Game Over Texts")]
        [SerializeField] private TMP_Text finalScoreText;
        [SerializeField] private TMP_Text deathReasonText;

        private Coroutine alertCoroutine;

        private void OnEnable()
        {
            if (GameManager.Instance != null)
            {
                Subscribe();
            }
        }

        private void Start()
        {
            if (alertText != null) alertText.gameObject.SetActive(false);

            if (GameManager.Instance != null)
            {
                Subscribe();
                HandleStateChanged(GameManager.Instance.State);
                HandleScoreChanged(GameManager.Instance.Score, GameManager.Instance.BestScore);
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
                GameManager.Instance.OnGameOver -= HandleGameOver;
            }

            if (WantedManager.Instance != null)
            {
                WantedManager.Instance.OnWantedChanged -= HandleWantedChanged;
                WantedManager.Instance.OnAlertMessage -= HandleAlertMessage;
            }
        }

        private void Subscribe()
        {
            GameManager.Instance.OnStateChanged -= HandleStateChanged;
            GameManager.Instance.OnScoreChanged -= HandleScoreChanged;
            GameManager.Instance.OnGameOver -= HandleGameOver;

            GameManager.Instance.OnStateChanged += HandleStateChanged;
            GameManager.Instance.OnScoreChanged += HandleScoreChanged;
            GameManager.Instance.OnGameOver += HandleGameOver;

            if (WantedManager.Instance != null)
            {
                WantedManager.Instance.OnWantedChanged -= HandleWantedChanged;
                WantedManager.Instance.OnAlertMessage -= HandleAlertMessage;

                WantedManager.Instance.OnWantedChanged += HandleWantedChanged;
                WantedManager.Instance.OnAlertMessage += HandleAlertMessage;
            }
        }

        private void HandleStateChanged(GameState state)
        {
            if (titlePanel != null) titlePanel.SetActive(state == GameState.Ready);
            if (hudPanel != null) hudPanel.SetActive(state == GameState.Playing);
            if (gameOverPanel != null) gameOverPanel.SetActive(state == GameState.GameOver);
        }

        private void HandleScoreChanged(int score, int bestScore)
        {
            if (scoreText != null) scoreText.text = $"SCORE : {score}";
            if (bestScoreText != null) bestScoreText.text = $"BEST : {bestScore}";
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

        private IEnumerator ShowAlertRoutine(string message, Color color)
        {
            alertText.text = message;
            alertText.color = color;
            alertText.gameObject.SetActive(true);

            yield return new WaitForSeconds(alertDuration);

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

        public void OnClickRestartButton()
        {
            GameManager.Instance?.RestartGame();
        }
    }
}
