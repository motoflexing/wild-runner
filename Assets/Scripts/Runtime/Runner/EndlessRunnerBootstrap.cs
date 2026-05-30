using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace WorldRunner.Runtime.Runner
{
    public static class EndlessRunnerBootstrap
    {
        private static readonly Vector3 PlayerStartPosition = new(0f, 0.5f, 0f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CreateRunnerScene()
        {
            if (Object.FindFirstObjectByType<RunnerPlayerController>() != null)
                return;

            GameObject player = CreatePlayer();
            SetupCamera(player.transform);
            CreateSegmentSpawner(player.transform);
            CreateScoreUi();
        }

        private static GameObject CreatePlayer()
        {
            GameObject player = GameObject.CreatePrimitive(PrimitiveType.Cube);
            player.name = "Player";
            player.transform.position = PlayerStartPosition;

            Rigidbody body = player.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            player.AddComponent<RunnerPlayerController>();
            return player;
        }

        private static void CreateSegmentSpawner(Transform player)
        {
            GameObject spawnerObject = new GameObject("Road Segment Spawner");
            RunnerSegmentSpawner spawner = spawnerObject.AddComponent<RunnerSegmentSpawner>();
            spawner.SetPlayer(player);
        }

        private static void CreateScoreUi()
        {
            GameObject canvasObject = new("Score Canvas");
            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasObject.AddComponent<CanvasScaler>();
            canvasObject.AddComponent<GraphicRaycaster>();

            Text scoreText = CreateText(canvasObject.transform, "Score Text", 28, TextAnchor.UpperLeft);
            scoreText.text = "Score: 0\nHigh Score: 0";

            RectTransform scoreRect = scoreText.rectTransform;
            scoreRect.anchorMin = new Vector2(0f, 1f);
            scoreRect.anchorMax = new Vector2(0f, 1f);
            scoreRect.pivot = new Vector2(0f, 1f);
            scoreRect.anchoredPosition = new Vector2(16f, -16f);
            scoreRect.sizeDelta = new Vector2(400f, 120f);

            CoinScore score = canvasObject.AddComponent<CoinScore>();
            score.SetText(scoreText);

            Text gameOverText = CreateText(canvasObject.transform, "Game Over Text", 52, TextAnchor.MiddleCenter);
            gameOverText.text = "Game Over\nPress R to Restart";
            gameOverText.enabled = false;

            RectTransform gameOverRect = gameOverText.rectTransform;
            gameOverRect.anchorMin = new Vector2(0.5f, 0.5f);
            gameOverRect.anchorMax = new Vector2(0.5f, 0.5f);
            gameOverRect.pivot = new Vector2(0.5f, 0.5f);
            gameOverRect.anchoredPosition = Vector2.zero;
            gameOverRect.sizeDelta = new Vector2(700f, 220f);

            RunnerGameState gameState = canvasObject.AddComponent<RunnerGameState>();
            gameState.SetGameOverText(gameOverText);
        }

        private static Text CreateText(Transform parent, string name, int size, TextAnchor alignment)
        {
            GameObject textObject = new(name);
            textObject.transform.SetParent(parent, false);

            Text text = textObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.alignment = alignment;
            text.color = Color.white;

            return text;
        }

        private static void SetupCamera(Transform player)
        {
            Camera camera = Camera.main;

            if (camera == null)
            {
                GameObject cameraObject = new("Main Camera");
                camera = cameraObject.AddComponent<Camera>();
                cameraObject.tag = "MainCamera";
            }

            camera.transform.position = new Vector3(0f, 5f, -8f);
            camera.transform.rotation = Quaternion.Euler(25f, 0f, 0f);
            camera.backgroundColor = new Color(0.55f, 0.75f, 0.95f);

            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.65f, 0.78f, 0.88f);
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 35f;
            RenderSettings.fogEndDistance = 140f;
            RenderSettings.ambientLight = new Color(0.75f, 0.82f, 0.9f);

            CameraFollow follow = camera.gameObject.GetComponent<CameraFollow>();
            if (follow == null)
                follow = camera.gameObject.AddComponent<CameraFollow>();

            follow.target = player;
        }
    }

    public sealed class CameraFollow : MonoBehaviour
    {
        public Transform target;
        public Vector3 offset = new(0f, 5f, -8f);
        public float followSmoothTime = 0.12f;

        private Vector3 followVelocity;

        private void LateUpdate()
        {
            if (target == null) return;

            Vector3 desiredPosition = target.position + offset;
            transform.position = Vector3.SmoothDamp(transform.position, desiredPosition, ref followVelocity, followSmoothTime);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(25f, 0f, 0f), 10f * Time.deltaTime);
        }
    }

    public sealed class RunnerSegmentSpawner : MonoBehaviour
    {
        private const float SegmentLength = 40f;
        private const int VisibleSegmentCount = 2;
        private const float DestroyDistanceBehindPlayer = 20f;

        private static readonly float[] LanePositions = { -3f, 0f, 3f };

        private readonly System.Collections.Generic.Queue<GameObject> segments = new();

        private Transform player;
        private float nextSegmentStartZ;

        private Material roadMaterial;
        private Material grassMaterial;
        private Material laneMaterial;
        private Material coinMaterial;
        private Material obstacleMaterial;
        private Material treeTrunkMaterial;
        private Material treeLeafMaterial;

        private void Awake()
        {
            roadMaterial = CreateMaterial(new Color(0.38f, 0.38f, 0.4f));
            grassMaterial = CreateMaterial(new Color(0.16f, 0.55f, 0.18f));
            laneMaterial = CreateMaterial(new Color(0.95f, 0.95f, 0.85f));
            coinMaterial = CreateMaterial(Color.yellow);
            obstacleMaterial = CreateMaterial(new Color(1f, 0.04f, 0.02f));
            treeTrunkMaterial = CreateMaterial(new Color(0.38f, 0.18f, 0.08f));
            treeLeafMaterial = CreateMaterial(new Color(0.05f, 0.42f, 0.12f));
        }

        private void Start()
        {
            for (int i = 0; i < VisibleSegmentCount; i++)
                SpawnSegment();
        }

        private void Update()
        {
            if (player == null) return;

            while (nextSegmentStartZ < player.position.z + SegmentLength * VisibleSegmentCount)
                SpawnSegment();

            while (segments.Count > 0)
            {
                GameObject oldestSegment = segments.Peek();
                float segmentEndZ = oldestSegment.transform.position.z + SegmentLength * 0.5f;

                if (segmentEndZ >= player.position.z - DestroyDistanceBehindPlayer)
                    break;

                Object.Destroy(segments.Dequeue());
            }
        }

        public void SetPlayer(Transform target)
        {
            player = target;
        }

        private void SpawnSegment()
        {
            float startZ = nextSegmentStartZ;
            float centerZ = startZ + SegmentLength * 0.5f;

            GameObject segment = GameObject.CreatePrimitive(PrimitiveType.Cube);
            segment.name = "Road Segment";
            segment.transform.position = new Vector3(0f, -0.1f, centerZ);
            segment.transform.localScale = new Vector3(10f, 0.2f, SegmentLength);
            segment.GetComponent<Renderer>().material = roadMaterial;

            SpawnGrass(segment.transform, centerZ);
            SpawnLaneDividers(segment.transform, startZ);
            SpawnTrees(segment.transform, startZ);
            SpawnCoins(segment.transform, startZ);
            SpawnObstacles(segment.transform, startZ);

            segments.Enqueue(segment);
            nextSegmentStartZ += SegmentLength;
        }

        private static Material CreateMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");

            if (shader == null)
                shader = Shader.Find("Universal Render Pipeline/Simple Lit");

            if (shader == null)
                shader = Shader.Find("Sprites/Default");

            Material material = new(shader);

            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);

            if (material.HasProperty("_Color"))
                material.SetColor("_Color", color);

            material.color = color;
            return material;
        }

        private void SpawnGrass(Transform parent, float centerZ)
        {
            CreateSceneryCube("Left Grass", parent, new Vector3(-8f, -0.08f, centerZ), new Vector3(6f, 0.08f, SegmentLength), grassMaterial);
            CreateSceneryCube("Right Grass", parent, new Vector3(8f, -0.08f, centerZ), new Vector3(6f, 0.08f, SegmentLength), grassMaterial);
        }

        private void SpawnLaneDividers(Transform parent, float segmentStartZ)
        {
            for (float z = segmentStartZ + 4f; z < segmentStartZ + SegmentLength; z += 8f)
            {
                CreateSceneryCube("Lane Divider", parent, new Vector3(-1.5f, 0.04f, z), new Vector3(0.12f, 0.04f, 3f), laneMaterial);
                CreateSceneryCube("Lane Divider", parent, new Vector3(1.5f, 0.04f, z), new Vector3(0.12f, 0.04f, 3f), laneMaterial);
            }
        }

        private void SpawnTrees(Transform parent, float segmentStartZ)
        {
            for (float z = segmentStartZ + 10f; z < segmentStartZ + SegmentLength; z += 20f)
            {
                CreateTree(parent, new Vector3(-10.5f, 0f, z + Random.Range(-1.5f, 1.5f)));
                CreateTree(parent, new Vector3(10.5f, 0f, z + Random.Range(-1.5f, 1.5f)));
            }
        }

        private void CreateTree(Transform parent, Vector3 position)
        {
            GameObject tree = new("Low Poly Tree");
            tree.transform.SetParent(parent, true);
            tree.transform.position = position;

            CreateSceneryCube("Tree Trunk", tree.transform, position + new Vector3(0f, 0.65f, 0f), new Vector3(0.35f, 1.3f, 0.35f), treeTrunkMaterial);

            GameObject leaves = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            leaves.name = "Tree Leaves";
            leaves.transform.position = position + new Vector3(0f, 1.7f, 0f);
            leaves.transform.localScale = new Vector3(1.35f, 1.1f, 1.35f);
            leaves.transform.SetParent(tree.transform, true);
            leaves.GetComponent<Renderer>().material = treeLeafMaterial;
            Object.Destroy(leaves.GetComponent<Collider>());
        }

        private static void CreateSceneryCube(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.position = position;
            cube.transform.localScale = scale;
            cube.GetComponent<Renderer>().material = material;
            Object.Destroy(cube.GetComponent<Collider>());
            cube.transform.SetParent(parent, true);
        }

        private void SpawnCoins(Transform parent, float segmentStartZ)
        {
            for (float z = segmentStartZ + 8f; z < segmentStartZ + SegmentLength - 4f; z += 8f)
            {
                foreach (float laneX in LanePositions)
                {
                    GameObject coin = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    coin.name = "Coin";
                    coin.transform.position = new Vector3(laneX, 0.6f, z);
                    coin.transform.localScale = Vector3.one * 0.45f;
                    coin.GetComponent<Renderer>().material = coinMaterial;

                    SphereCollider collider = coin.GetComponent<SphereCollider>();
                    collider.isTrigger = true;

                    coin.AddComponent<CoinPickup>();
                    coin.AddComponent<CoinRotator>();
                    coin.transform.SetParent(parent, true);
                }
            }
        }

        private void SpawnObstacles(Transform parent, float segmentStartZ)
        {
            for (float z = segmentStartZ + 18f; z < segmentStartZ + SegmentLength - 4f; z += 16f)
            {
                float laneX = LanePositions[Random.Range(0, LanePositions.Length)];

                GameObject obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
                obstacle.name = "Obstacle";
                obstacle.transform.position = new Vector3(laneX, 0.8f, z);
                obstacle.transform.localScale = new Vector3(1.35f, 1.6f, 1.35f);
                obstacle.GetComponent<Renderer>().material = obstacleMaterial;

                BoxCollider collider = obstacle.GetComponent<BoxCollider>();
                collider.isTrigger = true;

                obstacle.AddComponent<ObstacleHit>();
                obstacle.transform.SetParent(parent, true);
            }
        }
    }

    public sealed class CoinRotator : MonoBehaviour
    {
        private void Update()
        {
            transform.Rotate(0f, 180f * Time.deltaTime, 0f, Space.World);
        }
    }

    public sealed class CoinPickup : MonoBehaviour
    {
        private void OnTriggerEnter(Collider other)
        {
            if (!other.TryGetComponent(out RunnerPlayerController _))
                return;

            CoinScore.AddCoin();
            Object.Destroy(gameObject);
        }
    }

    public sealed class ObstacleHit : MonoBehaviour
    {
        private void OnTriggerEnter(Collider other)
        {
            if (other.TryGetComponent(out RunnerPlayerController player))
                player.Die();
        }
    }

    public sealed class CoinScore : MonoBehaviour
    {
        private const string HighScoreKey = "WorldRunnerHighScore";

        private static CoinScore instance;

        private int score;
        private int highScore;
        private Text scoreText;
        private RunnerPlayerController player;

        private void Awake()
        {
            instance = this;
            highScore = PlayerPrefs.GetInt(HighScoreKey, 0);
            player = Object.FindFirstObjectByType<RunnerPlayerController>();
        }

        public void SetText(Text text)
        {
            scoreText = text;
            UpdateScoreText();
        }

        public static void AddCoin()
        {
            if (instance == null) return;

            instance.score++;
            instance.UpdateHighScore();
            instance.UpdatePlayerSpeed();
            instance.UpdateScoreText();
        }

        private void UpdateHighScore()
        {
            if (score <= highScore) return;

            highScore = score;
            PlayerPrefs.SetInt(HighScoreKey, highScore);
            PlayerPrefs.Save();
        }

        private void UpdatePlayerSpeed()
        {
            if (player == null)
                player = Object.FindFirstObjectByType<RunnerPlayerController>();

            if (player != null)
                player.SetSpeedLevel(score / 20);
        }

        private void UpdateScoreText()
        {
            if (scoreText != null)
                scoreText.text = $"Score: {score}\nHigh Score: {highScore}";
        }
    }

    public sealed class RunnerGameState : MonoBehaviour
    {
        private static RunnerGameState instance;

        private Text gameOverText;

        private void Awake()
        {
            instance = this;
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void SetGameOverText(Text text)
        {
            gameOverText = text;
        }

        public static void ShowGameOver()
        {
            if (instance == null || instance.gameOverText == null) return;

            instance.gameOverText.enabled = true;
        }
    }
}