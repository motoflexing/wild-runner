using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace WorldRunner.Runtime.Runner
{
    public sealed class RunnerPlayerController : MonoBehaviour
    {
        [Header("Forward Run")]
        [SerializeField] private float forwardSpeed = 8f;
        [SerializeField] private float speedIncreasePerLevel = 1f;

        [Header("Lane Movement")]
        [SerializeField] private float laneWidth = 3f;
        [SerializeField] private float laneChangeSpeed = 12f;

        private const int LeftLane = -1;
        private const int CenterLane = 0;
        private const int RightLane = 1;

        private int currentLane = CenterLane;
        private float baseForwardSpeed;
        private bool isDead;

        private void Awake()
        {
            baseForwardSpeed = forwardSpeed;
        }

        private void Update()
        {
            ReadRestartInput();

            if (isDead)
            {
                return;
            }

            ReadLaneInput();
            MovePlayer();
        }

        public void Die()
        {
            if (isDead)
            {
                return;
            }

            isDead = true;
            RunnerGameState.ShowGameOver();
        }

        public void SetSpeedLevel(int speedLevel)
        {
            forwardSpeed = baseForwardSpeed + speedIncreasePerLevel * speedLevel;
        }

        private static void ReadRestartInput()
        {
            Keyboard keyboard = Keyboard.current;

            if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
        }

        private void ReadLaneInput()
        {
            Keyboard keyboard = Keyboard.current;

            if (keyboard == null)
            {
                return;
            }

            if (keyboard.aKey.wasPressedThisFrame)
            {
                currentLane--;
            }
            else if (keyboard.dKey.wasPressedThisFrame)
            {
                currentLane++;
            }

            currentLane = Mathf.Clamp(currentLane, LeftLane, RightLane);
        }

        private void MovePlayer()
        {
            Vector3 position = transform.position;
            float targetX = currentLane * laneWidth;

            position.x = Mathf.MoveTowards(position.x, targetX, laneChangeSpeed * Time.deltaTime);
            position.z += forwardSpeed * Time.deltaTime;

            transform.position = position;
        }
    }
}
