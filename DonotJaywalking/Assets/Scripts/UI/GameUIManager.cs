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

        [Header("Game Over Texts")]
        [SerializeField] private TMP_Text finalScoreText;
        [SerializeField] private TMP_Text deathReasonText;

        private void OnEnable()
        {
            if (GameManager.Instance != null)
            {
                Subscribe();
            }
        }

        private void Start()
        {
            if (GameManager.Instance != null)
            {
                Subscribe();
                HandleStateChanged(GameManager.Instance.State);
                HandleScoreChanged(GameManager.Instance.Score, GameManager.Instance.BestScore);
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
        }

        private void Subscribe()
        {
            GameManager.Instance.OnStateChanged -= HandleStateChanged;
            GameManager.Instance.OnScoreChanged -= HandleScoreChanged;
            GameManager.Instance.OnGameOver -= HandleGameOver;

            GameManager.Instance.OnStateChanged += HandleStateChanged;
            GameManager.Instance.OnScoreChanged += HandleScoreChanged;
            GameManager.Instance.OnGameOver += HandleGameOver;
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
