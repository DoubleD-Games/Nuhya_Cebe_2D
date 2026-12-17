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
        private bool _editTurretPoint;

        [MenuItem("Tools/Modern Warfare RTS/Редактор точек крепления башни")]
        private static void OpenWindow()
        {
            VehicleVisualProfileEditorWindow window = GetWindow<VehicleVisualProfileEditorWindow>();
            window.titleContent = new GUIContent("Крепление башни");
            window.minSize = new Vector2(360f, 280f);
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
            EditorGUILayout.LabelField("Настройка корпуса и башни", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Используются одиночные спрайты. Корпус и башня вращаются программно; " +
                "точки крепления задаются относительно геометрического центра изображения.",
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
                EditorGUILayout.HelpBox("Спрайт башни пока не назначен. Точку крепления можно настроить заранее.", MessageType.Warning);

            EditorGUILayout.Space(6f);
            DrawVectorField("Точка крепления на корпусе", _profile.BodyTurretMountOffset, true);
            DrawVectorField("Точка крепления на башне", _profile.TurretMountOffset, false);

            _editTurretPoint = EditorGUILayout.Toggle(
                "Изолированное редактирование точки башни", _editTurretPoint);
            _showPreview = EditorGUILayout.Toggle("Предпросмотр в Scene View", _showPreview);

            if (GUILayout.Button("Перерисовать Scene View"))
                SceneView.RepaintAll();

            EditorGUILayout.HelpBox(
                "В обычном режиме отображается совмещение корпуса и башни. " +
                "В режиме изолированного редактирования можно перетаскивать точку башни отдельно.",
                MessageType.None);
        }

        private void DrawVectorField(string label, Vector2 current, bool bodyPoint)
        {
            EditorGUI.BeginChangeCheck();
            Vector2 value = EditorGUILayout.Vector2Field(label, current);
            if (!EditorGUI.EndChangeCheck())
                return;

            Undo.RecordObject(_profile, "Изменение точки крепления башни");
            if (bodyPoint)
                _profile.SetBodyTurretMountOffset(value);
            else
                _profile.SetTurretMountOffset(value);

            EditorUtility.SetDirty(_profile);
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
            if (!_showPreview || _profile == null)
            {
                SetPreviewEnabled(false);
                return;
            }

            CreatePreviewObjects();

            if (_editTurretPoint)
                DrawTurretPointPreview();
            else
                DrawAlignmentPreview();
        }

        private void DrawTurretPointPreview()
        {
            if (!_profile.HasTurret)
            {
                SetPreviewEnabled(false);
                return;
            }

            Sprite turret = _profile.TurretSprite;
            _bodyRenderer.enabled = false;
            _turretRenderer.sprite = turret;
            Vector2 turretPivotAtOrigin = Rotate(
                GetRectCenterOffset(turret), _profile.TurretRotationOffset);
            _turretObject.transform.position = new Vector3(
                -turretPivotAtOrigin.x, -turretPivotAtOrigin.y, 0f);
            _turretObject.transform.rotation =
                Quaternion.Euler(0f, 0f, _profile.TurretRotationOffset);
            _turretRenderer.enabled = true;

            Vector2 point = Rotate(_profile.TurretMountOffset, _profile.TurretRotationOffset);
            Vector3 handle = new Vector3(point.x, point.y, -0.02f);
            Handles.color = Color.yellow;
            Handles.DrawWireDisc(handle, Vector3.forward, 0.12f);
            Handles.Label(handle + Vector3.up * 0.18f, "Точка крепления башни");

            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.PositionHandle(handle, Quaternion.identity);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(_profile, "Перемещение точки крепления башни");
                _profile.SetTurretMountOffset(Rotate(new Vector2(moved.x, moved.y), -_profile.TurretRotationOffset));
                EditorUtility.SetDirty(_profile);
            }
        }

        private void DrawAlignmentPreview()
        {
            if (!_profile.HasBody)
            {
                SetPreviewEnabled(false);
                return;
            }

            Sprite body = _profile.BodySprite;
            Vector2 bodyOffset = GetRectCenterOffset(body);
            _bodyRenderer.sprite = body;
            Vector2 bodyPivotAtOrigin = Rotate(bodyOffset, _profile.BodyRotationOffset);
            _bodyObject.transform.position = new Vector3(
                -bodyPivotAtOrigin.x, -bodyPivotAtOrigin.y, 0f);
            _bodyObject.transform.rotation =
                Quaternion.Euler(0f, 0f, _profile.BodyRotationOffset);
            _bodyRenderer.enabled = true;

            Vector2 bodyMount = _profile.BodyTurretMountOffset;
            if (_profile.HasTurret)
            {
                Sprite turret = _profile.TurretSprite;
                Vector2 bodyMountWorld = Rotate(bodyMount, _profile.BodyRotationOffset);
                Vector2 turretMountWorld = Rotate(_profile.TurretMountOffset, _profile.TurretRotationOffset);
                Vector2 turretCenter = bodyMountWorld - turretMountWorld;
                Vector2 turretPivot = turretCenter - Rotate(GetRectCenterOffset(turret), _profile.TurretRotationOffset);

                _turretRenderer.sprite = turret;
                _turretObject.transform.position =
                    new Vector3(turretPivot.x, turretPivot.y, -0.001f);
                _turretObject.transform.rotation =
                    Quaternion.Euler(0f, 0f, _profile.TurretRotationOffset);
                _turretRenderer.enabled = true;
            }
            else
            {
                _turretRenderer.enabled = false;
            }

            Vector2 bodyMountWorldForHandle = Rotate(bodyMount, _profile.BodyRotationOffset);
            Vector3 handle = new Vector3(bodyMountWorldForHandle.x, bodyMountWorldForHandle.y, -0.02f);
            Handles.color = Color.green;
            Handles.DrawWireDisc(handle, Vector3.forward, 0.12f);
            Handles.Label(handle + Vector3.up * 0.18f, "Точка крепления корпуса");

            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.PositionHandle(handle, Quaternion.identity);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(_profile, "Перемещение точки крепления корпуса");
                _profile.SetBodyTurretMountOffset(Rotate(new Vector2(moved.x, moved.y), -_profile.BodyRotationOffset));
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