using UnityEditor;
using UnityEngine;

namespace ModernWarfareRTS.Presentation.Units.Editor
{
    /// <summary>
    /// Редактор точек соединения башни с корпусом.
    /// В Scene View спрайт показывается в мировом начале координат.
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
        private bool _sceneCallbackRegistered;

        [MenuItem("Tools/Modern Warfare RTS/Редактор точек крепления башни")]
        private static void OpenWindow()
        {
            VehicleVisualProfileEditorWindow window =
                GetWindow<VehicleVisualProfileEditorWindow>();

            window.titleContent = new GUIContent("Точки крепления");
            window.minSize = new Vector2(360f, 260f);
            window.Show();
        }

        private void OnEnable()
        {
            RegisterSceneCallback();
        }

        private void OnDisable()
        {
            UnregisterSceneCallback();
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField(
                "Редактор крепления башни",
                EditorStyles.boldLabel
            );

            EditorGUILayout.HelpBox(
                "Точки задаются в локальных единицах относительно геометрического центра изображения. " +
                "Индекс точки корпуса соответствует индексу кадра корпуса.",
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
                    "Угол кадра при равномерных 32 направлениях",
                    (360f * _frameIndex / frameCount).ToString("F2") + "° от первого кадра"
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
                    sceneView.Repaint();
                }
            }

            EditorGUILayout.EndHorizontal();

            EditorGUILayout.HelpBox(
                "Открой Scene View. Предпросмотр размещается в мировом начале координат (0, 0, 0). " +
                "Перетаскивай маркеры непосредственно в Scene View.",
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
                "Точка крепления башни",
                _profile.TurretMountOffset
            );

            if (EditorGUI.EndChangeCheck())
                SetTurretPoint(newValue);

            EditorGUILayout.LabelField(
                "Кадров башни",
                turretCount.ToString()
            );
        }

        private void DrawAlignmentControls(int bodyCount, int turretCount)
        {
            if (bodyCount == 0 || turretCount == 0)
                return;

            Vector2 bodyPoint =
                _profile.GetBodyTurretMountOffset(_frameIndex);

            Vector2 turretPoint = _profile.TurretMountOffset;
            Vector2 difference = bodyPoint - turretPoint;

            EditorGUILayout.LabelField(
                "Точка корпуса",
                bodyPoint.ToString("F3")
            );

            EditorGUILayout.LabelField(
                "Точка башни",
                turretPoint.ToString("F3")
            );

            EditorGUILayout.LabelField(
                "Смещение центра башни",
                difference.ToString("F3")
            );

            EditorGUILayout.HelpBox(
                "В этом режиме обе точки показываются вместе. " +
                "Центр башни смещается на разницу между точками, чтобы соединить их.",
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

        private void RegisterSceneCallback()
        {
            if (_sceneCallbackRegistered)
                return;

            SceneView.duringSceneGui += OnSceneGUI;
            _sceneCallbackRegistered = true;
        }

        private void UnregisterSceneCallback()
        {
            if (!_sceneCallbackRegistered)
                return;

            SceneView.duringSceneGui -= OnSceneGUI;
            _sceneCallbackRegistered = false;
        }

        private void OnSceneGUI(SceneView sceneView)
        {
            if (!_showScenePreview || _profile == null)
                return;

            Sprite bodySprite = GetFrame(
                _profile.BodyFrames,
                _frameIndex
            );

            Sprite turretSprite = GetFrame(
                _profile.TurretFrames,
                _frameIndex
            );

            if (_editMode == EditMode.BodyMountPoints)
            {
                if (bodySprite == null)
                    return;

                DrawSpritePreview(bodySprite, Vector2.zero, new Color(1f, 1f, 1f, 0.85f));
                DrawBodyMountHandles();
            }
            else if (_editMode == EditMode.TurretMountPoint)
            {
                if (turretSprite == null)
                    return;

                DrawSpritePreview(turretSprite, Vector2.zero, new Color(1f, 1f, 1f, 0.85f));
                DrawTurretMountHandle(Vector2.zero);
            }
            else
            {
                if (bodySprite == null || turretSprite == null)
                    return;

                Vector2 bodyMount =
                    _profile.GetBodyTurretMountOffset(_frameIndex);

                Vector2 turretMount = _profile.TurretMountOffset;
                Vector2 turretCenterOffset = bodyMount - turretMount;

                DrawSpritePreview(bodySprite, Vector2.zero, new Color(0.35f, 0.75f, 1f, 0.8f));
                DrawSpritePreview(turretSprite, turretCenterOffset, new Color(1f, 1f, 1f, 0.8f));

                Vector3 joint = new Vector3(bodyMount.x, bodyMount.y, 0f);
                Handles.color = Color.green;
                Handles.DrawWireDisc(joint, Vector3.forward, 0.12f);
                Handles.Label(joint + Vector3.up * 0.18f, "Соединение");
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

                for (int i = 0; i < points.Length; i++)
                {
                    Vector2 next = points[(i + 1) % points.Length];

                    Handles.DrawLine(
                        new Vector3(points[i].x, points[i].y, 0f),
                        new Vector3(next.x, next.y, 0f)
                    );
                }
            }

            for (int i = 0; i < points.Length; i++)
            {
                bool selected = i == _selectedBodyPoint;

                if (!_showAllBodyPoints && !selected)
                    continue;

                Vector3 position = new Vector3(
                    points[i].x,
                    points[i].y,
                    0f
                );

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
                    i.ToString()
                );
            }
        }

        private void DrawTurretMountHandle(Vector2 centerOffset)
        {
            Vector2 mount = _profile.TurretMountOffset;
            Vector3 position = new Vector3(
                centerOffset.x + mount.x,
                centerOffset.y + mount.y,
                0f
            );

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
                SetTurretPoint(new Vector2(
                    moved.x - centerOffset.x,
                    moved.y - centerOffset.y
                ));
            }

            Handles.Label(
                position + Vector3.up * size,
                "Точка башни"
            );
        }

        private static Sprite GetFrame(Sprite[] frames, int index)
        {
            if (frames == null || frames.Length == 0)
                return null;

            return frames[Mathf.Clamp(index, 0, frames.Length - 1)];
        }

        private static void DrawSpritePreview(
            Sprite sprite,
            Vector2 centerOffset,
            Color tint)
        {
            if (sprite == null || sprite.texture == null)
                return;

            Vector3 centerWorld = new Vector3(
                centerOffset.x,
                centerOffset.y,
                0f
            );

            Vector2 centerGui = HandleUtility.WorldToGUIPoint(centerWorld);
            Vector2 rightGui = HandleUtility.WorldToGUIPoint(
                centerWorld + Vector3.right
            );
            Vector2 upGui = HandleUtility.WorldToGUIPoint(
                centerWorld + Vector3.up
            );

            float pixelsPerWorldX = Vector2.Distance(centerGui, rightGui);
            float pixelsPerWorldY = Vector2.Distance(centerGui, upGui);

            if (pixelsPerWorldX <= 0.001f || pixelsPerWorldY <= 0.001f)
                return;

            // Используем единый масштаб по обеим осям, чтобы не искажать пропорции спрайта.
            // Геометрическое среднее устойчиво работает при небольшом наклоне Scene View.
            float pixelsPerWorld = Mathf.Sqrt(pixelsPerWorldX * pixelsPerWorldY);
            float ppu = Mathf.Max(0.0001f, sprite.pixelsPerUnit);

            float width = sprite.rect.width / ppu * pixelsPerWorld;
            float height = sprite.rect.height / ppu * pixelsPerWorld;

            Rect drawRect = new Rect(
                centerGui.x - width * 0.5f,
                centerGui.y - height * 0.5f,
                width,
                height
            );

            Rect textureRect;

            try
            {
                textureRect = sprite.textureRect;
            }
            catch
            {
                textureRect = sprite.rect;
            }

            Texture texture = sprite.texture;

            Rect uvRect = new Rect(
                textureRect.x / texture.width,
                textureRect.y / texture.height,
                textureRect.width / texture.width,
                textureRect.height / texture.height
            );

            if (Event.current.type != EventType.Repaint)
                return;

            Color previousColor = GUI.color;
            Handles.BeginGUI();
            GUI.color = tint;
            GUI.DrawTextureWithTexCoords(
                drawRect,
                texture,
                uvRect,
                true
            );
            GUI.color = previousColor;
            Handles.EndGUI();
        }
    }
}