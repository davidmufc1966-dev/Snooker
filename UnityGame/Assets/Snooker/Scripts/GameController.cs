using System;
using System.Collections.Generic;
using SnookerPhysics;
using SnookerRules;
using UnityEngine;

namespace SnookerUnity
{
    /// <summary>
    /// The game itself: two players taking turns on one computer.
    ///
    /// It owns a <see cref="Frame"/> (the rules and scores) and a <see cref="TableView"/>
    /// (what you see). Each shot goes: aim with the mouse, set power and spin, shoot,
    /// watch the balls move, read the referee's call.
    ///
    /// The on-screen controls use Unity's simple built-in "IMGUI" system so that no
    /// extra set-up is needed in the Unity editor.
    /// </summary>
    public sealed class GameController : MonoBehaviour
    {
        public static GameController Instance { get; private set; }

        private const float MinPower = 0.3f, MaxPower = 7.0f;   // metres per second
        private const float MaxTipOffset = 0.6f;                // beyond this a real cue would miscue
        private const float CueLength = 1.45f;

        private readonly Table _table = Table.Standard;
        private Frame _frame;
        private TableView _view;

        private Camera _camera;
        private Transform _cue;
        private Transform _aimLine;

        // The shot being lined up.
        private double _aimAngle;           // radians; 0 = straight up the table
        private float _power = 2.0f;
        private float _tipSide, _tipHeight;

        // The shot being watched.
        private bool _animating;
        private ShotPlayback _playback;
        private double _shotTime;
        private string _pendingMessage = "";

        // What the players are told.
        private string _message = "";

        // Camera.
        private bool _topView;
        private float _zoom = 1.0f;
        private Vector3 _cameraTarget;
        private Vector3 _cameraDirection = Vector3.forward;

        // Cue ball placement in the D.
        private float _placeAcross, _placeBack;
        private string _placeProblem = "";

        private bool _dragging;
        private GUIStyle _label, _centred, _big, _boxed;

        // ---- Starting up ----

        private void Awake()
        {
            Instance = this;
            _view = new TableView(_table);
            SetUpCameraAndLight();
            SetUpCueAndAimLine();
            NewFrame();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void SetUpCameraAndLight()
        {
            _camera = Camera.main;
            if (_camera == null)
            {
                var cameraObject = new GameObject("Main Camera");
                cameraObject.tag = "MainCamera";
                _camera = cameraObject.AddComponent<Camera>();
                cameraObject.AddComponent<AudioListener>();
            }
            _camera.nearClipPlane = 0.02f;   // the balls are small, so the camera must be able to get close
            _camera.farClipPlane = 60f;
            _camera.fieldOfView = 50f;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.05f, 0.07f, 0.06f);

            var lightObject = new GameObject("Table Light");
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 0.7f;
            light.shadows = LightShadows.Soft;
            lightObject.transform.rotation = Quaternion.Euler(65f, 25f, 0f);
            RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.45f);
        }

        private void SetUpCueAndAimLine()
        {
            GameObject cue = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cue.name = "Cue";
            Destroy(cue.GetComponent<Collider>());
            cue.transform.localScale = new Vector3(0.012f, CueLength / 2f, 0.012f);
            cue.GetComponent<Renderer>().sharedMaterial = TableView.MakeMaterial(new Color(0.80f, 0.62f, 0.36f), 0.5f);
            _cue = cue.transform;

            GameObject line = GameObject.CreatePrimitive(PrimitiveType.Cube);
            line.name = "Aim Line";
            Destroy(line.GetComponent<Collider>());
            line.GetComponent<Renderer>().sharedMaterial = TableView.MakeMaterial(new Color(1f, 1f, 1f), 0f);
            _aimLine = line.transform;
        }

        private void NewFrame()
        {
            _frame = Frame.Start(_table);
            _animating = false;
            _view.ShowBalls(_frame.Balls);
            _message = "New frame. Player 1 to break: place the cue ball in the D, aim, and shoot.";
            _power = 4.0f;
            _tipSide = 0f;
            _tipHeight = 0f;

            // Start by aiming at the end of the back row of reds, the usual break-off.
            Vec2 cue = _frame.Balls[Rack.CueBall].Position;
            Vec2 target = _frame.Balls[Rack.BallCount - 1].Position;
            _aimAngle = Math.Atan2(target.Z - cue.Z, target.X - cue.X);

            ReadPlacementFromCueBall();
        }

        // ---- Every frame ----

        private void Update()
        {
            if (_animating) AdvanceShot(Time.deltaTime);
            UpdateCueAndAimLine();
            UpdateCamera(Time.deltaTime);
        }

        private void AdvanceShot(float seconds)
        {
            // The whole shot was worked out when the cue struck. Here we just read off
            // where every ball is at the current moment, so the picture is always exact
            // however fast or slow the computer is.
            _shotTime += Math.Min(seconds, 0.1f);
            _view.ShowBalls(_playback.StateAt(_shotTime));

            if (_shotTime >= _playback.TravelDuration + 0.3) FinishShot();
        }

        private void FinishShot()
        {
            _animating = false;
            _view.ShowBalls(_frame.Balls);   // the frame holds the official positions, re-spots included
            _message = _pendingMessage;
            ReadPlacementFromCueBall();
        }

        private void Shoot()
        {
            if (_animating || _frame.IsOver) return;

            ShotResult result;
            try
            {
                result = _frame.PlayShot(_power, _aimAngle, _tipSide, _tipHeight);
            }
            catch (Exception problem)
            {
                Debug.LogException(problem);
                _message = "That shot could not be played: " + problem.Message;
                return;
            }

            _playback = result.Playback;
            _shotTime = 0.0;
            _pendingMessage = result.Description;
            _message = "";
            _animating = true;
        }

        // ---- The cue, the aiming line and the camera ----

        private bool CanAim { get { return !_animating && !_frame.IsOver; } }

        private void UpdateCueAndAimLine()
        {
            bool show = CanAim;
            if (_cue.gameObject.activeSelf != show) _cue.gameObject.SetActive(show);
            if (_aimLine.gameObject.activeSelf != show) _aimLine.gameObject.SetActive(show);
            if (!show) return;

            Vector3 cueBall = TableView.ToScene(_frame.Balls[Rack.CueBall].Position);
            Vector3 direction = TableView.DirectionInScene(_aimAngle);
            Vector3 right = Vector3.Cross(Vector3.up, direction);
            float radius = TableView.BallRadius;

            // The cue: its tip sits just behind the cue ball, at the chosen spot on the ball,
            // drawn back further for a harder shot. The butt is raised slightly, as in real life.
            Vector3 tipTarget = cueBall + right * (_tipSide * radius) + Vector3.up * (_tipHeight * radius);
            Vector3 alongCue = (direction - Vector3.up * 0.06f).normalized;
            Vector3 tip = tipTarget - alongCue * (radius + 0.015f + _power * 0.03f);
            _cue.position = tip - alongCue * (CueLength / 2f);
            _cue.rotation = Quaternion.FromToRotation(Vector3.up, alongCue);

            // The aiming line: a thin white strip on the cloth in front of the cue ball.
            const float lineLength = 1.5f;
            _aimLine.position = new Vector3(cueBall.x, 0.0006f, cueBall.z) + direction * (radius + lineLength / 2f);
            _aimLine.rotation = Quaternion.LookRotation(direction, Vector3.up);
            _aimLine.localScale = new Vector3(0.003f, 0.0008f, lineLength);
        }

        private void UpdateCamera(float seconds)
        {
            Vector3 position;
            Quaternion rotation;

            if (_topView)
            {
                // Straight down, with the black end at the top of the screen.
                position = new Vector3(0f, 4.4f * _zoom, 0f);
                rotation = Quaternion.Euler(90f, 0f, 0f);
            }
            else
            {
                // Behind the cue ball, looking along the shot. It stays put while the balls are moving.
                if (CanAim)
                {
                    _cameraTarget = TableView.ToScene(_frame.Balls[Rack.CueBall].Position);
                    _cameraDirection = TableView.DirectionInScene(_aimAngle);
                }
                position = _cameraTarget - _cameraDirection * (1.15f * _zoom) + Vector3.up * (0.55f * _zoom);
                Vector3 lookAt = _cameraTarget + _cameraDirection * 0.6f;
                rotation = Quaternion.LookRotation(lookAt - position, Vector3.up);
            }

            float blend = 1f - Mathf.Exp(-10f * seconds);
            _camera.transform.position = Vector3.Lerp(_camera.transform.position, position, blend);
            _camera.transform.rotation = Quaternion.Slerp(_camera.transform.rotation, rotation, blend);
        }

        // ---- Placing the cue ball in the D ----

        private double BaulkLine { get { return -_table.Length / 2.0 + Rack.BaulkLineDistance; } }

        private void ReadPlacementFromCueBall()
        {
            Vec2 cue = _frame.Balls[Rack.CueBall].Position;
            _placeAcross = (float)cue.Z;
            _placeBack = (float)(BaulkLine - cue.X);
            _placeProblem = "";
        }

        private void TryPlaceCueBall()
        {
            var wanted = new Vec2(BaulkLine - _placeBack, _placeAcross);
            string problem;
            if (_frame.CanPlaceCueBall(wanted, out problem))
            {
                _frame.PlaceCueBall(wanted);
                _view.ShowBalls(_frame.Balls);
                _placeProblem = "";
            }
            else
            {
                _placeProblem = problem;
            }
        }

        // ---- On-screen controls ----

        private void OnGUI()
        {
            if (_frame == null) return;
            MakeStyles();

            // Draw everything as if the window were 900 units tall, so it scales with the screen.
            float scale = Screen.height / 900f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale;
            const float height = 900f;

            var scoreArea = new Rect(10f, 10f, width - 20f, 60f);
            var controlArea = new Rect(10f, height - 330f, 360f, 320f);
            var buttonArea = new Rect(width - 200f, 80f, 190f, 110f);

            DrawScoreboard(scoreArea);
            DrawMessage(new Rect(10f, 80f, Mathf.Min(width - 230f, 820f), 84f));
            DrawControls(controlArea);
            DrawButtons(buttonArea);
            GUI.Label(new Rect(380f, height - 40f, width - 390f, 30f),
                "Drag to aim (hold Shift for fine aim)  |  Left/Right: fine aim  |  Up/Down: power  |  Scroll: zoom  |  Space: shoot  |  T: top view", _label);

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            GUI.Label(new Rect(380f, height - 110f, width - 390f, 64f),
                "If the controls do not respond: in Unity choose Edit > Project Settings > Player > Other Settings > Active Input Handling, set it to Both, and let Unity restart.", _boxed);
#endif

            HandleMouseAndKeys(scoreArea, controlArea, buttonArea);
        }

        private void MakeStyles()
        {
            if (_label != null) return;
            _label = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true };
            _label.normal.textColor = Color.white;
            _centred = new GUIStyle(_label) { alignment = TextAnchor.MiddleCenter };
            _big = new GUIStyle(_label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _boxed = new GUIStyle(GUI.skin.box) { fontSize = 16, wordWrap = true, alignment = TextAnchor.MiddleLeft };
            _boxed.normal.textColor = Color.white;
            _boxed.padding = new RectOffset(10, 10, 6, 6);
        }

        private void DrawScoreboard(Rect area)
        {
            GUI.Box(area, GUIContent.none);
            float third = area.width / 3f;
            int player = _frame.CurrentPlayer;
            bool over = _frame.IsOver;

            string one = (!over && player == 0 ? "> " : "") + "Player 1:  " + _frame.Scores[0];
            string two = "Player 2:  " + _frame.Scores[1] + (!over && player == 1 ? " <" : "");
            string middle = over
                ? "Frame over"
                : "Break " + _frame.CurrentBreak + "   |   On " + _frame.BallOn + "   |   Reds left " + _frame.RedsRemaining;

            GUI.Label(new Rect(area.x, area.y, third, area.height), one, _big);
            GUI.Label(new Rect(area.x + third, area.y, third, area.height), middle, _centred);
            GUI.Label(new Rect(area.x + 2f * third, area.y, third, area.height), two, _big);
        }

        private void DrawMessage(Rect area)
        {
            if (string.IsNullOrEmpty(_message)) return;
            GUI.Label(area, _message, _boxed);
        }

        private void DrawControls(Rect area)
        {
            GUI.Box(area, GUIContent.none);
            GUILayout.BeginArea(new Rect(area.x + 12f, area.y + 8f, area.width - 24f, area.height - 16f));

            GUI.enabled = CanAim;

            GUILayout.Label("Power: " + _power.ToString("0.0") + " m/s", _label);
            _power = GUILayout.HorizontalSlider(_power, MinPower, MaxPower);

            GUILayout.Label("Tip left / right: " + _tipSide.ToString("+0.00;-0.00;0.00"), _label);
            _tipSide = GUILayout.HorizontalSlider(_tipSide, -MaxTipOffset, MaxTipOffset);

            GUILayout.Label("Tip low / high: " + _tipHeight.ToString("+0.00;-0.00;0.00") + (_tipHeight < -0.05f ? "  (back spin)" : _tipHeight > 0.05f ? "  (top spin)" : ""), _label);
            _tipHeight = GUILayout.HorizontalSlider(_tipHeight, -MaxTipOffset, MaxTipOffset);

            if (_frame.CueBallInHand && CanAim)
            {
                GUILayout.Label("Cue ball in hand. Move it in the D:", _label);
                float across = GUILayout.HorizontalSlider(_placeAcross, -(float)Rack.DRadius, (float)Rack.DRadius);
                float back = GUILayout.HorizontalSlider(_placeBack, 0f, (float)Rack.DRadius);
                if (!Mathf.Approximately(across, _placeAcross) || !Mathf.Approximately(back, _placeBack))
                {
                    _placeAcross = across;
                    _placeBack = back;
                    TryPlaceCueBall();
                }
                if (!string.IsNullOrEmpty(_placeProblem)) GUILayout.Label(_placeProblem, _label);
            }

            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Centre the tip", GUILayout.Height(26f)))
            {
                _tipSide = 0f;
                _tipHeight = 0f;
            }
            if (GUILayout.Button("Shoot  (Space)", GUILayout.Height(40f))) Shoot();

            GUI.enabled = true;
            GUILayout.EndArea();
        }

        private void DrawButtons(Rect area)
        {
            GUILayout.BeginArea(area);
            if (GUILayout.Button(_topView ? "Cue view  (T)" : "Top view  (T)", GUILayout.Height(34f))) _topView = !_topView;
            if (GUILayout.Button("New frame", GUILayout.Height(34f))) NewFrame();
            GUILayout.EndArea();
        }

        private void HandleMouseAndKeys(Rect scoreArea, Rect controlArea, Rect buttonArea)
        {
            Event e = Event.current;
            bool overPanel = scoreArea.Contains(e.mousePosition) || controlArea.Contains(e.mousePosition) || buttonArea.Contains(e.mousePosition);

            switch (e.type)
            {
                case EventType.MouseDown:
                    if (e.button == 0) _dragging = !overPanel && GUIUtility.hotControl == 0;
                    break;

                case EventType.MouseUp:
                    _dragging = false;
                    break;

                case EventType.MouseDrag:
                    if (_dragging && CanAim)
                    {
                        _aimAngle += e.delta.x * (e.shift ? 0.0004 : 0.003);
                        e.Use();
                    }
                    break;

                case EventType.ScrollWheel:
                    if (!overPanel)
                    {
                        _zoom = Mathf.Clamp(_zoom * (1f + e.delta.y * 0.03f), 0.35f, 2.5f);
                        e.Use();
                    }
                    break;

                case EventType.KeyDown:
                    HandleKey(e);
                    break;
            }
        }

        private void HandleKey(Event e)
        {
            switch (e.keyCode)
            {
                case KeyCode.LeftArrow:
                    if (CanAim) _aimAngle -= e.shift ? 0.0003 : 0.002;
                    e.Use();
                    break;
                case KeyCode.RightArrow:
                    if (CanAim) _aimAngle += e.shift ? 0.0003 : 0.002;
                    e.Use();
                    break;
                case KeyCode.UpArrow:
                    if (CanAim) _power = Mathf.Clamp(_power + 0.1f, MinPower, MaxPower);
                    e.Use();
                    break;
                case KeyCode.DownArrow:
                    if (CanAim) _power = Mathf.Clamp(_power - 0.1f, MinPower, MaxPower);
                    e.Use();
                    break;
                case KeyCode.Space:
                    Shoot();
                    e.Use();
                    break;
                case KeyCode.T:
                    _topView = !_topView;
                    e.Use();
                    break;
            }
        }
    }
}
