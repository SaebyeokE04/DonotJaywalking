using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DoNotJaywalking.Core
{
    public enum GameState
    {
        Ready,
        Playing,
        Paused,
        GameOver
    }

    /// <summary>
    /// 게임 전체 흐름(대기 -> 플레이 -> 게임오버 -> 재시작)과 점수/최고기록을 관리합니다.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        private const string BestScoreKey = "DoNotJaywalking_BestScore";

        public GameState State { get; private set; } = GameState.Ready;
        public int Score { get; private set; }
        public int MaxForwardRow { get; private set; }
        public int BestScore { get; private set; }
        public int Coins { get; private set; }
        public string DeathReason { get; private set; } = string.Empty;

        public event Action<GameState> OnStateChanged;
        public event Action<int, int> OnScoreChanged;
        public event Action<int> OnCoinsChanged;
        public event Action<string, Color> OnAlertMessage;
        public event Action<string> OnGameOver;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            Time.timeScale = 1f;
            BestScore = PlayerPrefs.GetInt(BestScoreKey, 0);
        }

        private void Start()
        {
            SetState(GameState.Ready);
            OnScoreChanged?.Invoke(Score, BestScore);
            OnCoinsChanged?.Invoke(Coins);
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (State == GameState.Ready || State == GameState.GameOver)
                {
                    QuitGame();
                    return;
                }
                else if (State == GameState.Playing || State == GameState.Paused)
                {
                    TogglePause();
                    return;
                }
            }

            if ((State == GameState.GameOver || State == GameState.Paused) && Input.GetKeyDown(KeyCode.R))
            {
                RestartGame();
            }

#if UNITY_EDITOR
            // 에디터 테스트 전용: F1 키로 점수 +50 (최종 .exe 빌드에서는 자동 제외됨)
            if (State == GameState.Playing && Input.GetKeyDown(KeyCode.F1))
            {
                AddBonusScore(50);
            }
#endif
        }

        public void TogglePause()
        {
            if (State == GameState.Playing)
            {
                Time.timeScale = 0f;
                SetState(GameState.Paused);
            }
            else if (State == GameState.Paused)
            {
                Time.timeScale = 1f;
                SetState(GameState.Playing);
            }
        }

        public void StartGame()
        {
            if (State != GameState.Ready) return;
            SetState(GameState.Playing);
        }

        /// <summary>
        /// 플레이어가 이전 최고 전진 행(Z)을 넘어설 때만 전진 점수를 부여합니다.
        /// </summary>
        public void UpdateForwardProgress(int currentGridZ)
        {
            if (State != GameState.Playing) return;

            if (currentGridZ > MaxForwardRow)
            {
                int gained = currentGridZ - MaxForwardRow;
                MaxForwardRow = currentGridZ;
                AddScore(gained);
            }
        }

        /// <summary>
        /// 아슬아슬 회피, 코인, 무단횡단 보너스 등 추가 점수 부여용
        /// </summary>
        public void AddBonusScore(int amount)
        {
            if (State != GameState.Playing || amount <= 0) return;
            AddScore(amount);
        }

        public void AddCoin(int coinCount, int bonusScore)
        {
            if (State != GameState.Playing) return;
            Coins += coinCount;
            OnCoinsChanged?.Invoke(Coins);

            if (bonusScore > 0)
            {
                AddScore(bonusScore);
            }
        }

        public void ShowAlert(string message, Color color)
        {
            OnAlertMessage?.Invoke(message, color);
        }

        private void AddScore(int amount)
        {
            Score += amount;
            if (Score > BestScore)
            {
                BestScore = Score;
                PlayerPrefs.SetInt(BestScoreKey, BestScore);
            }

            OnScoreChanged?.Invoke(Score, BestScore);
        }

        public void TriggerGameOver(string reason)
        {
            if (State == GameState.GameOver) return;

            Time.timeScale = 1f;
            DeathReason = reason;
            PlayerPrefs.Save();
            SetState(GameState.GameOver);
            SoundManager.Instance?.PlayGameOver();
            OnGameOver?.Invoke(reason);
            Debug.Log($"[GameManager] 게임오버: {reason} | 최종 점수: {Score} (최고: {BestScore})");
        }

        public void RestartGame()
        {
            Time.timeScale = 1f;
            Scene currentScene = SceneManager.GetActiveScene();
            SceneManager.LoadScene(currentScene.buildIndex);
        }

        public void QuitGame()
        {
            Time.timeScale = 1f;
            PlayerPrefs.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void SetState(GameState newState)
        {
            State = newState;
            OnStateChanged?.Invoke(State);
        }
    }
}
