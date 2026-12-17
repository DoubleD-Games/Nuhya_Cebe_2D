using UnityEditor;
using UnityEngine;

namespace ModernWarfareRTS.Presentation.Units.Editor
{
    /// <summary>
    /// Редактор точек соединения башни с корпусом.
    /// Для предпросмотра используются настоящие SpriteRenderer,
    /// поэтому Unity сама учитывает размеры, PPU и Sprite Pivot.
    /// </summary>
    public sealed class VehicleVisualProfileEditorWindow : EditorWindow
    {
        private enum EditMode
        {
            BodyMountPoints,
            TurretMountPoint,
            AlignmentPreview
        }

        private UnitVehicleVisualProfile _profile;
        private EditMode _editMode;
        private int _frameIndex;
        private int _selectedBodyPoint;
        private bool _showAllBodyPoints = true;
        private bool _showScenePreview = true;

        private GameObject _bodyPreviewObject;
        private GameObject _turretPreviewObject;
        private SpriteRenderer _bodyPreviewRenderer;
        private SpriteRenderer _turretPreviewRenderer;

        [MenuItem("Tools/Modern Warfare RTS/Редактор точек крепления башни")]
        private static void OpenWindow()
        {
            VehicleVisualProfileEditorWindow window =
                GetWindow<VehicleVisualProfileEditorWindow>();

            window.titleContent = new GUIContent("Точки крепления");
            window.minSize = new Vector2(380f, 320f);
            window.Show();
        }

        private void OnEnable()
        {
            CreatePreviewObjects();
            SceneView.duringSceneGui += OnSceneGUI;
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= OnSceneGUI;
            DestroyPreviewObjects();
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField(
                "Редактор крепления башни",
                EditorStyles.boldLabel
            );

            EditorGUILayout.HelpBox(
                "Все точки крепления задаются относительно геометрического центра изображения. " +
                "Геометрический центр вычисляется с учётом фактического Sprite Pivot.",
                MessageType.Info
            );

            UnitVehicleVisualProfile selectedProfile =
                (UnitVehicleVisualProfile)EditorGUILayout.ObjectField(
                    "Профиль техники",
                    _profile,
                    typeof(UnitVehicleVisualProfile),
                    false
                );

            if (selectedProfile != _profile)
            {
                _profile = selectedProfile;
                _frameIndex = 0;
                _selectedBodyPoint = 0;
                SceneView.RepaintAll();
            }

            if (_profile == null)
            {
                EditorGUILayout.HelpBox(
                    "Назначь профиль техники, чтобы начать настройку.",
                    MessageType.Warning
                );
                return;
            }

            int bodyCount = _profile.BodyFrames == null
                ? 0
                : _profile.BodyFrames.Length;

            int turretCount = _profile.TurretFrames == null
                ? 0
                : _profile.TurretFrames.Length;

            EditorGUILayout.Space(6f);

            int selectedMode = EditorGUILayout.Popup(
                "Режим",
                (int)_editMode,
                new[] { "Точки корпуса", "Точка башни", "Проверка соединения" }
            );
            _editMode = (EditMode)selectedMode;

            int frameCount = _editMode == EditMode.TurretMountPoint
                ? turretCount
                : bodyCount;

            if (_editMode == EditMode.AlignmentPreview)
                frameCount = Mathf.Min(bodyCount, turretCount);

            if (frameCount > 0)
            {
                _frameIndex = Mathf.Clamp(_frameIndex, 0, frameCount - 1);

                EditorGUILayout.BeginHorizontal();

                if (GUILayout.Button("◀", GUILayout.Width(36f)))
                    _frameIndex = (_frameIndex - 1 + frameCount) % frameCount;

                _frameIndex = EditorGUILayout.IntSlider(
                    "Кадр",
                    _frameIndex,
                    0,
                    frameCount - 1
                );

                if (GUILayout.Button("▶", GUILayout.Width(36f)))
                    _frameIndex = (_frameIndex + 1) % frameCount;

                EditorGUILayout.EndHorizontal();

                EditorGUILayout.LabelField(
                    "Номер кадра",
                    (_frameIndex + 1) + " из " + frameCount
                );
            }
            else
            {
                EditorGUILayout.HelpBox(
                    _editMode == EditMode.TurretMountPoint
                        ? "В профиле пока нет кадров башни."
                        : "В профиле пока нет кадров корпуса.",
                    MessageType.Warning
                );
            }

            EditorGUILayout.Space(4f);

            switch (_editMode)
            {
                case EditMode.BodyMountPoints:
                    DrawBodyPointControls(bodyCount);
                    break;

                case EditMode.TurretMountPoint:
                    DrawTurretPointControls(turretCount);
                    break;

                case EditMode.AlignmentPreview:
                    DrawAlignmentControls(bodyCount, turretCount);
                    break;
            }

            EditorGUILayout.Space(6f);

            _showScenePreview = EditorGUILayout.Toggle(
                "Показывать предпросмотр в Scene View",
                _showScenePreview
            );

            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button("Перерисовать Scene View"))
                SceneView.RepaintAll();

            if (GUILayout.Button("Фокус на начало координат"))
            {
                SceneView sceneView = SceneView.lastActiveSceneView;

                if (sceneView != null)
                {
                    sceneView.pivot = Vector3.zero;
                    sceneView.size = 5f;
                    sceneView.orthographic = true;
                        }
            }

            EditorGUILayout.EndHorizontal();

            EditorGUILayout.HelpBox(
                "Предпросмотр находится в начале координат Scene View. " +
                "Перетаскивай жёлтый маркер для изменения выбранной точки.",
                MessageType.None
            );

            if (GUI.changed)
                SceneView.RepaintAll();
        }

        private void DrawBodyPointControls(int bodyCount)
        {
            if (bodyCount == 0)
                return;

            _showAllBodyPoints = EditorGUILayout.Toggle(
                "Показывать все точки",
                _showAllBodyPoints
            );

            _selectedBodyPoint = Mathf.Clamp(
                _selectedBodyPoint,
                0,
                bodyCount - 1
            );

            _selectedBodyPoint = EditorGUILayout.IntSlider(
                "Редактируемая точка",
                _selectedBodyPoint,
                0,
                bodyCount - 1
            );

            Vector2 value = _profile.GetBodyTurretMountOffset(_selectedBodyPoint);
            EditorGUI.BeginChangeCheck();

            Vector2 newValue = EditorGUILayout.Vector2Field(
                "Смещение от центра",
                value
            );

            if (EditorGUI.EndChangeCheck())
                SetBodyPoint(_selectedBodyPoint, newValue);

            EditorGUILayout.LabelField(
                "Всего точек корпуса",
                bodyCount.ToString()
            );
        }

        private void DrawTurretPointControls(int turretCount)
        {
            if (turretCount == 0)
                return;

            EditorGUI.BeginChangeCheck();

            Vector2 newValue = EditorGUILayout.Vector2Field(
                "Точка крепления башни (кадр 0)",
                _profile.TurretMountOffset
            );

            if (EditorGUI.EndChangeCheck())
                SetTurretPoint(newValue);

            Vector2 rotated = UnitDirectionalSpriteSelector.RotateOffsetForFrame(
                _profile.TurretMountOffset,
                _frameIndex,
                turretCount,
                _profile.TurretFramesClockwise
            );

            EditorGUILayout.LabelField(
                "Положение точки в выбранном кадре",
                rotated.ToString("F3")
            );

            EditorGUILayout.LabelField(
                "Кадров башни",
                turretCount.ToString()
            );
        }

        private void DrawAlignmentControls(int bodyCount, int turretCount)
        {
            if (bodyCount == 0 || turretCount == 0)
                return;

            int turretFrameIndex = GetCorrespondingFrameIndex(
                _frameIndex,
                bodyCount,
                turretCount
            );

            Vector2 bodyPoint =
                _profile.GetBodyTurretMountOffset(_frameIndex);

            Vector2 turretPoint =
                UnitDirectionalSpriteSelector.RotateOffsetForFrame(
                    _profile.TurretMountOffset,
                    turretFrameIndex,
                    turretCount,
                    _profile.TurretFramesClockwise
                );

            EditorGUILayout.LabelField(
                "Точка корпуса",
                bodyPoint.ToString("F3")
            );

            EditorGUILayout.LabelField(
                "Точка башни в выбранном направлении",
                turretPoint.ToString("F3")
            );

            EditorGUILayout.LabelField(
                "Смещение геометрического центра башни",
                (bodyPoint - turretPoint).ToString("F3")
            );

            EditorGUILayout.HelpBox(
                "Башня автоматически смещается так, чтобы её точка крепления совпала с точкой корпуса. " +
                "Поворот локальной точки башни учитывает номер кадра и направление последовательности.",
                MessageType.Info
            );
        }

        private void SetBodyPoint(int index, Vector2 value)
        {
            if (_profile == null)
                return;

            Undo.RecordObject(_profile, "Изменение точки крепления корпуса");
            _profile.SetBodyTurretMountOffset(index, value);
            EditorUtility.SetDirty(_profile);
            SceneView.RepaintAll();
        }

        private void SetTurretPoint(Vector2 value)
        {
            if (_profile == null)
                return;

            Undo.RecordObject(_profile, "Изменение точки крепления башни");
            _profile.SetTurretMountOffset(value);
            EditorUtility.SetDirty(_profile);
            SceneView.RepaintAll();
        }

        private void CreatePreviewObjects()
        {
            if (_bodyPreviewObject == null)
            {
                _bodyPreviewObject = new GameObject("Предпросмотр корпуса")
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
                _bodyPreviewObject.layer = LayerMask.NameToLayer("Ignore Raycast");

                _bodyPreviewRenderer =
                    _bodyPreviewObject.AddComponent<SpriteRenderer>();

                _bodyPreviewRenderer.sortingOrder = 32760;
            }

            if (_turretPreviewObject == null)
            {
                _turretPreviewObject = new GameObject("Предпросмотр башни")
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
                _turretPreviewObject.layer = LayerMask.NameToLayer("Ignore Raycast");

                _turretPreviewRenderer =
                    _turretPreviewObject.AddComponent<SpriteRenderer>();

                _turretPreviewRenderer.sortingOrder = 32761;
            }
        }

        private void DestroyPreviewObjects()
        {
            if (_bodyPreviewObject != null)
                DestroyImmediate(_bodyPreviewObject);

            if (_turretPreviewObject != null)
                DestroyImmediate(_turretPreviewObject);

            _bodyPreviewObject = null;
            _turretPreviewObject = null;
            _bodyPreviewRenderer = null;
            _turretPreviewRenderer = null;
        }

        private void OnSceneGUI(SceneView sceneView)
        {
            if (!_showScenePreview || _profile == null)
            {
                SetPreviewEnabled(false);
                return;
            }

            CreatePreviewObjects();

            Sprite bodySprite = GetFrame(
                _profile.BodyFrames,
                _editMode == EditMode.TurretMountPoint ? 0 : _frameIndex
            );

            Sprite turretSprite = GetFrame(
                _profile.TurretFrames,
                _editMode == EditMode.BodyMountPoints ? 0 : _frameIndex
            );

            if (_editMode == EditMode.BodyMountPoints)
            {
                if (bodySprite == null)
                {
                    SetPreviewEnabled(false);
                    return;
                }

                SetSpritePreview(
                    _bodyPreviewRenderer,
                    bodySprite,
                    -UnitDirectionalSpriteSelector.GetSpriteRectCenterOffset(bodySprite)
                );

                SetRendererEnabled(_bodyPreviewRenderer, true);
                SetRendererEnabled(_turretPreviewRenderer, false);

                DrawImageCenterAndPivot(
                    bodySprite,
                    _bodyPreviewObject.transform.position,
                    "Центр корпуса"
                );

                DrawBodyMountHandles();
            }
            else if (_editMode == EditMode.TurretMountPoint)
            {
                if (turretSprite == null)
                {
                    SetPreviewEnabled(false);
                    return;
                }

                SetSpritePreview(
                    _turretPreviewRenderer,
                    turretSprite,
                    -UnitDirectionalSpriteSelector.GetSpriteRectCenterOffset(turretSprite)
                );

                SetRendererEnabled(_bodyPreviewRenderer, false);
                SetRendererEnabled(_turretPreviewRenderer, true);

                DrawImageCenterAndPivot(
                    turretSprite,
                    _turretPreviewObject.transform.position,
                    "Центр башни"
                );

                DrawTurretMountHandle();
            }
            else
            {
                if (bodySprite == null || turretSprite == null)
                {
                    SetPreviewEnabled(false);
                    return;
                }

                int bodyCount = _profile.BodyFrames.Length;
                int turretCount = _profile.TurretFrames.Length;
                int turretFrameIndex = GetCorrespondingFrameIndex(
                    _frameIndex,
                    bodyCount,
                    turretCount
                );

                turretSprite = _profile.TurretFrames[turretFrameIndex];

                Vector2 bodyMount =
                    _profile.GetBodyTurretMountOffset(_frameIndex);

                Vector2 rotatedTurretMount =
                    UnitDirectionalSpriteSelector.RotateOffsetForFrame(
                        _profile.TurretMountOffset,
                        turretFrameIndex,
                        turretCount,
                        _profile.TurretFramesClockwise
                    );

                Vector2 turretCenter = bodyMount - rotatedTurretMount;

                SetSpritePreview(
                    _bodyPreviewRenderer,
                    bodySprite,
                    -UnitDirectionalSpriteSelector.GetSpriteRectCenterOffset(bodySprite)
                );

                SetSpritePreview(
                    _turretPreviewRenderer,
                    turretSprite,
                    turretCenter - UnitDirectionalSpriteSelector.GetSpriteRectCenterOffset(turretSprite)
                );

                SetRendererEnabled(_bodyPreviewRenderer, true);
                SetRendererEnabled(_turretPreviewRenderer, true);

                DrawImageCenterAndPivot(
                    bodySprite,
                    _bodyPreviewObject.transform.position,
                    "Центр корпуса"
                );

                DrawImageCenterAndPivot(
                    turretSprite,
                    _turretPreviewObject.transform.position,
                    "Центр башни"
                );

                Vector3 joint = new Vector3(bodyMount.x, bodyMount.y, -0.05f);

                Handles.color = Color.green;
                Handles.DrawWireDisc(joint, Vector3.forward, 0.12f);
                Handles.Label(joint + Vector3.up * 0.18f, "Совмещённые точки");
                Handles.DrawLine(
                    new Vector3(turretCenter.x, turretCenter.y, -0.05f),
                    joint
                );

                float error = Vector2.Distance(
                    bodyMount,
                    turretCenter + rotatedTurretMount
                );

                Handles.color = error <= 0.0001f ? Color.green : Color.red;
                Handles.Label(
                    joint + Vector3.down * 0.2f,
                    "Ошибка соединения: " + error.ToString("F5")
                );
            }


        }

        private void DrawBodyMountHandles()
        {
            Vector2[] points = _profile.BodyTurretMountOffsets;

            if (points == null || points.Length == 0)
                return;

            if (_showAllBodyPoints && points.Length > 1)
            {
                Handles.color = new Color(0.2f, 0.65f, 1f, 0.75f);

                for (int i = 0; i < points.Length - 1; i++)
                {
                    Handles.DrawLine(
                        ToWorld(points[i]),
                        ToWorld(points[i + 1])
                    );
                }

                Handles.DrawLine(
                    ToWorld(points[points.Length - 1]),
                    ToWorld(points[0])
                );
            }

            for (int i = 0; i < points.Length; i++)
            {
                bool selected = i == _selectedBodyPoint;

                if (!_showAllBodyPoints && !selected)
                    continue;

                Vector3 position = ToWorld(points[i]);
                Handles.color = selected
                    ? Color.yellow
                    : new Color(0.2f, 0.65f, 1f, 1f);

                float size = HandleUtility.GetHandleSize(position) *
                             (selected ? 0.09f : 0.055f);

                if (selected)
                {
                    EditorGUI.BeginChangeCheck();

                    Vector3 moved = Handles.FreeMoveHandle(
                        position,
                        size,
                        Vector3.zero,
                        Handles.SphereHandleCap
                    );

                    if (EditorGUI.EndChangeCheck())
                    {
                        SetBodyPoint(
                            i,
                            new Vector2(moved.x, moved.y)
                        );
                    }
                }
                else
                {
                    Handles.SphereHandleCap(
                        0,
                        position,
                        Quaternion.identity,
                        size,
                        EventType.Repaint
                    );
                }

                Handles.Label(
                    position + Vector3.up * size,
                    i + " (" +
                    points[i].x.ToString("F2") + ", " +
                    points[i].y.ToString("F2") + ")"
                );
            }
        }

        private void DrawTurretMountHandle()
        {
            int turretCount = _profile.TurretFrames.Length;

            Vector2 displayedPoint =
                UnitDirectionalSpriteSelector.RotateOffsetForFrame(
                    _profile.TurretMountOffset,
                    _frameIndex,
                    turretCount,
                    _profile.TurretFramesClockwise
                );

            Vector3 position = ToWorld(displayedPoint);

            Handles.color = Color.yellow;
            float size = HandleUtility.GetHandleSize(position) * 0.1f;

            EditorGUI.BeginChangeCheck();

            Vector3 moved = Handles.FreeMoveHandle(
                position,
                size,
                Vector3.zero,
                Handles.SphereHandleCap
            );

            if (EditorGUI.EndChangeCheck())
            {
                Vector2 movedPoint = new Vector2(moved.x, moved.y);
                Vector2 basePoint = UnitDirectionalSpriteSelector.RotateOffsetForFrame(
                    movedPoint,
                    turretCount - (_frameIndex % turretCount),
                    turretCount,
                    _profile.TurretFramesClockwise
                );

                SetTurretPoint(basePoint);
            }

            Handles.Label(
                position + Vector3.up * size,
                "Точка башни"
            );
        }

        private void DrawImageCenterAndPivot(
            Sprite sprite,
            Vector3 pivotWorld,
            string label)
        {
            Vector3 center = pivotWorld + (Vector3)UnitDirectionalSpriteSelector.GetSpriteRectCenterOffset(sprite);

            Handles.color = Color.white;
            Handles.DrawLine(
                center + Vector3.left * 0.12f,
                center + Vector3.right * 0.12f
            );
            Handles.DrawLine(
                center + Vector3.down * 0.12f,
                center + Vector3.up * 0.12f
            );

            Handles.color = new Color(1f, 0.5f, 0.2f, 1f);
            Handles.DrawWireDisc(pivotWorld, Vector3.forward, 0.07f);
            Handles.DrawLine(pivotWorld, center);
            Handles.Label(center + Vector3.up * 0.18f, label);
            Handles.Label(
                pivotWorld + Vector3.down * 0.15f,
                "Sprite Pivot"
            );
        }

        private void SetSpritePreview(
            SpriteRenderer renderer,
            Sprite sprite,
            Vector2 pivotPosition)
        {
            renderer.sprite = sprite;
            renderer.transform.position = new Vector3(
                pivotPosition.x,
                pivotPosition.y,
                -0.04f
            );
            renderer.transform.rotation = Quaternion.identity;
            renderer.transform.localScale = Vector3.one;
        }

        private void SetPreviewEnabled(bool value)
        {
            SetRendererEnabled(_bodyPreviewRenderer, value);
            SetRendererEnabled(_turretPreviewRenderer, value);
        }

        private static void SetRendererEnabled(
            SpriteRenderer renderer,
            bool value)
        {
            if (renderer != null)
                renderer.enabled = value;
        }

        private static Vector3 ToWorld(Vector2 point)
        {
            return new Vector3(point.x, point.y, -0.05f);
        }

        private static int GetCorrespondingFrameIndex(
            int sourceIndex,
            int sourceCount,
            int targetCount)
        {
            if (sourceCount <= 1 || targetCount <= 1)
                return 0;

            float normalized = (float)sourceIndex / sourceCount;
            int index = Mathf.RoundToInt(normalized * targetCount);

            return Mathf.Clamp(index, 0, targetCount - 1);
        }

        private static Sprite GetFrame(Sprite[] frames, int index)
        {
            if (frames == null || frames.Length == 0)
                return null;

            return frames[Mathf.Clamp(index, 0, frames.Length - 1)];
        }
    }
}