using UnityEditor;
using UnityEngine;

namespace ModernWarfareRTS.Presentation.Units.Editor
{
    public sealed class VehicleVisualProfileEditorWindow : EditorWindow
    {
        private UnitVehicleVisualProfile _profile;
        private GameObject _bodyObject;
        private GameObject _turretObject;
        private SpriteRenderer _bodyRenderer;
        private SpriteRenderer _turretRenderer;
        private bool _showPreview = true;

        [MenuItem("Tools/Modern Warfare RTS/Редактор точки крепления башни")]
        private static void OpenWindow()
        {
            VehicleVisualProfileEditorWindow window = GetWindow<VehicleVisualProfileEditorWindow>();
            window.titleContent = new GUIContent("Крепление башни");
            window.minSize = new Vector2(360f, 240f);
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
            EditorGUILayout.LabelField("Настройка крепления башни", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Pivot спрайта башни является точкой её вращения и крепления. " +
                "Настраивается только положение Pivot башни на спрайте и точка крепления на корпусе.",
                MessageType.Info);

            UnitVehicleVisualProfile selected =
                (UnitVehicleVisualProfile)EditorGUILayout.ObjectField(
                    "Профиль техники", _profile, typeof(UnitVehicleVisualProfile), false);

            if (selected != _profile)
            {
                _profile = selected;
                SceneView.RepaintAll();
            }

            if (_profile == null)
            {
                EditorGUILayout.HelpBox("Назначь профиль техники.", MessageType.Warning);
                return;
            }

            if (!_profile.HasBody)
                EditorGUILayout.HelpBox("В профиле не назначен спрайт корпуса.", MessageType.Warning);
            if (!_profile.HasTurret)
                EditorGUILayout.HelpBox("В профиле не назначен спрайт башни.", MessageType.Warning);

            EditorGUILayout.Space(6f);
            EditorGUI.BeginChangeCheck();
            Vector2 mount = EditorGUILayout.Vector2Field(
                "Точка крепления на корпусе", _profile.BodyTurretMountOffset);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(_profile, "Изменение точки крепления башни");
                _profile.SetBodyTurretMountOffset(mount);
                EditorUtility.SetDirty(_profile);
                SceneView.RepaintAll();
            }

            _showPreview = EditorGUILayout.Toggle("Предпросмотр в Scene View", _showPreview);
            if (GUILayout.Button("Перерисовать Scene View"))
                SceneView.RepaintAll();
        }

        private void CreatePreviewObjects()
        {
            if (_bodyObject == null)
            {
                _bodyObject = new GameObject("Предпросмотр корпуса")
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
                _bodyRenderer = _bodyObject.AddComponent<SpriteRenderer>();
                _bodyRenderer.sortingOrder = 32760;
            }

            if (_turretObject == null)
            {
                _turretObject = new GameObject("Предпросмотр башни")
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
                _turretRenderer = _turretObject.AddComponent<SpriteRenderer>();
                _turretRenderer.sortingOrder = 32761;
            }
        }

        private void OnSceneGUI(SceneView sceneView)
        {
            if (!_showPreview || _profile == null || !_profile.HasBody)
            {
                SetPreviewEnabled(false);
                return;
            }

            CreatePreviewObjects();
            DrawAlignmentPreview();
        }

        private void DrawAlignmentPreview()
        {
            Sprite body = _profile.BodySprite;
            Vector2 bodyCenterOffset = GetRectCenterOffset(body);
            Vector2 bodyPivotOffset = Rotate(bodyCenterOffset, _profile.BodyRotationOffset);

            _bodyRenderer.sprite = body;
            _bodyObject.transform.position = new Vector3(
                -bodyPivotOffset.x, -bodyPivotOffset.y, 0f);
            _bodyObject.transform.rotation =
                Quaternion.Euler(0f, 0f, _profile.BodyRotationOffset);
            _bodyRenderer.enabled = true;

            Vector2 bodyMount = Rotate(
                _profile.BodyTurretMountOffset, _profile.BodyRotationOffset);

            if (_profile.HasTurret)
            {
                _turretRenderer.sprite = _profile.TurretSprite;
                _turretObject.transform.position =
                    new Vector3(bodyMount.x, bodyMount.y, -0.001f);
                _turretObject.transform.rotation =
                    Quaternion.Euler(0f, 0f, _profile.TurretRotationOffset);
                _turretRenderer.enabled = true;
            }
            else
            {
                _turretRenderer.enabled = false;
            }

            Vector3 handle = new Vector3(bodyMount.x, bodyMount.y, -0.02f);
            Handles.color = Color.green;
            Handles.DrawWireDisc(handle, Vector3.forward, 0.12f);
            Handles.Label(handle + Vector3.up * 0.18f, "Pivot башни / крепление корпуса");

            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.PositionHandle(handle, Quaternion.identity);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(_profile, "Перемещение точки крепления башни");
                _profile.SetBodyTurretMountOffset(
                    Rotate(new Vector2(moved.x, moved.y), -_profile.BodyRotationOffset));
                EditorUtility.SetDirty(_profile);
            }
        }

        private static Vector2 Rotate(Vector2 value, float degrees)
        {
            float radians = degrees * Mathf.Deg2Rad;
            float sin = Mathf.Sin(radians);
            float cos = Mathf.Cos(radians);
            return new Vector2(value.x * cos - value.y * sin, value.x * sin + value.y * cos);
        }

        private static Vector2 GetRectCenterOffset(Sprite sprite)
        {
            if (sprite == null)
                return Vector2.zero;

            float ppu = Mathf.Max(0.0001f, sprite.pixelsPerUnit);
            Vector2 center = new Vector2(sprite.rect.width * 0.5f, sprite.rect.height * 0.5f);
            return (center - sprite.pivot) / ppu;
        }

        private void SetPreviewEnabled(bool value)
        {
            if (_bodyRenderer != null) _bodyRenderer.enabled = value;
            if (_turretRenderer != null) _turretRenderer.enabled = value;
        }

        private void DestroyPreviewObjects()
        {
            if (_bodyObject != null) DestroyImmediate(_bodyObject);
            if (_turretObject != null) DestroyImmediate(_turretObject);
            _bodyObject = null;
            _turretObject = null;
            _bodyRenderer = null;
            _turretRenderer = null;
        }
    }
}