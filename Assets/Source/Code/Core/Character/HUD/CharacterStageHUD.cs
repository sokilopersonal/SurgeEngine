using Coffee.UIExtensions;
using SurgeEngine.Source.Code.Core.Character.System;
using SurgeEngine.Source.Code.Core.Character.System.Characters.Sonic;
using SurgeEngine.Source.Code.Gameplay.CommonObjects;
using SurgeEngine.Source.Code.Gameplay.CommonObjects.Collectables;
using SurgeEngine.Source.Code.Gameplay.CommonObjects.GoalRing;
using SurgeEngine.Source.Code.Gameplay.CommonObjects.HUD;
using SurgeEngine.Source.Code.Gameplay.CommonObjects.System;
using SurgeEngine.Source.Code.Gameplay.UI;
using SurgeEngine.Source.Code.Infrastructure.Custom;
using SurgeEngine.Source.Code.Infrastructure.Tools.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Zenject;

namespace SurgeEngine.Source.Code.Core.Character.HUD
{
    public class CharacterStageHUD : MonoBehaviour
    {
        private const string TimeFormat = "<mspace=0.7em>";
        private const string ScoreFormat = "<mspace=1.0em>";

        [Header("Stage")]
        [SerializeField] private TMP_Text timeBar;
        [SerializeField] private TMP_Text scoreBar;

        [Header("Ring Counter")]
        [SerializeField] private Image ringCounter;
        [SerializeField] private Animator ringCounterAnimator;
        [SerializeField] private Animator ringBumpAnimator;
        [SerializeField] private UIParticle ringLossParticlesPrefab;
        public Image RingCounterRect => ringCounter;
        public Animator RingCounterAnimator => ringCounterAnimator;
        public Animator RingBumpAnimator => ringBumpAnimator;

        [Header("Ring HUD")]
        [SerializeField] private RingHUD ringHUDPrefab;
        [SerializeField] private TMP_Text ringCountText;
        
        [SerializeField] private HomingIcon homingIcon;

        [Header("Boost Bar")]
        [SerializeField] private BoostBarController boostBarController;

        [Inject] private CharacterBase _character;
        [Inject] private DiContainer _instantiator;
        [Inject] private GameSettings _gameSettings;
        
        private Camera _camera;
        private Canvas _canvas;
        private HomingTargetDetector _homingTargetDetector;
        private GoalRingScreen _goalRingScreen;
        private int _lastRingCount = -1;
        private int _lastScore = -1;
        private int _lastTime = -1;
        private bool _homingIconShown;

        private void Awake()
        {
            _camera = _character.Camera.GetCamera();
            _canvas = GetComponent<Canvas>();
            _character.TryGetComponent(out _homingTargetDetector);
            _homingIconShown = homingIcon.gameObject.activeSelf;
        }

        private void OnEnable()
        {
            ObjectEvents.OnObjectTriggered += OnObjectTriggered;
            _character.Life.OnRingLoss += OnRingLoss;
        }

        private void OnDisable()
        {
            ObjectEvents.OnObjectTriggered -= OnObjectTriggered;
            _character.Life.OnRingLoss -= OnRingLoss;

            if (_goalRingScreen != null)
            {
                _goalRingScreen.OnFlashEnd -= OnGoalFlashEnd;
                _goalRingScreen = null;
            }
        }

        private void Update()
        {
            UpdateRingCount();
            boostBarController.UpdateBoostBar();
            UpdateHomingTarget();
            UpdateHUDText(Stage.Instance.Data);

            if (_gameSettings.IsDebug)
            {
                if (Keyboard.current.f1Key.wasPressedThisFrame)
                {
                    _canvas.enabled = !_canvas.enabled;
                }
            }
        }

        private void UpdateRingCount()
        {
            int ringCount = Stage.Instance.Data.RingCount;
            if (ringCount == _lastRingCount)
                return;

            _lastRingCount = ringCount;
            ringCountText.text = $"{ringCount:000}";
        }

        private void UpdateHUDText(StageData stageData)
        {
            int time = Mathf.FloorToInt(stageData.Time * 100f);
            if (time != _lastTime)
            {
                _lastTime = time;
                timeBar.text = $"{TimeFormat}{GetTimeInString(stageData.Time)}";
            }

            if (stageData.Score != _lastScore)
            {
                _lastScore = stageData.Score;
                scoreBar.text = $"{ScoreFormat}{stageData.Score:000000}";
            }
        }

        private void UpdateHomingTarget()
        {
            if (_homingTargetDetector == null)
                _character.TryGetComponent(out _homingTargetDetector);

            if (_homingTargetDetector == null)
                return;

            var target = _homingTargetDetector.Target;
            if (target)
            {
                bool isVisible = _camera.IsObjectInView(target.transform);
                if (isVisible != _homingIconShown)
                {
                    _homingIconShown = isVisible;
                    homingIcon.gameObject.SetActive(isVisible);
                }

                homingIcon.Activate();
                if (isVisible) homingIcon.transform.position = _camera.WorldToScreenPoint(target.transform.position);
            }
            else if (_homingIconShown)
            {
                _homingIconShown = false;
                homingIcon.gameObject.SetActive(false);
            }
        }

        private void OnObjectTriggered(StageObject obj)
        {
            if (obj is Ring ring)
            {
                if (!ring.IsSuperRing)
                {
                    RingHUD ringHUDInstance = Instantiate(ringHUDPrefab, obj.transform.position, obj.transform.rotation);
                    _instantiator.InjectGameObject(ringHUDInstance.gameObject);
                    ringHUDInstance.Initialize(this);
                }
            }

            if (obj is GoalRing goalRing)
            {
                var screen = goalRing.CurrentGoalScreen;
                if (screen == _goalRingScreen)
                    return;

                if (_goalRingScreen != null)
                    _goalRingScreen.OnFlashEnd -= OnGoalFlashEnd;

                _goalRingScreen = screen;
                _goalRingScreen.OnFlashEnd += OnGoalFlashEnd;
            }
        }

        private void OnGoalFlashEnd()
        {
            if (_goalRingScreen != null)
                _goalRingScreen.OnFlashEnd -= OnGoalFlashEnd;

            _goalRingScreen = null;
            gameObject.SetActive(false);
        }

        private void OnRingLoss()
        {
            var instance = Instantiate(ringLossParticlesPrefab, ringCounter.transform);
            Destroy(instance.gameObject, 2);
        }
        
        private static string GetTimeInString(float time)
        {
            int milliseconds = Mathf.FloorToInt(time * 100f) % 100;
            int seconds = Mathf.FloorToInt(time % 60);
            int minutes = Mathf.FloorToInt(time / 60);
            return $"{minutes:00}:{seconds:00}:{milliseconds:00}";
        }
    }
}