using UnityEditor;
using UnityEngine;

namespace ModernWarfareRTS.Presentation.Units.Editor
{
    /// <summary>
    /// Позволяет настраивать точки крепления башни непосредственно в Scene View.
    /// </summary>
    [CustomEditor(typeof(UnitVehicleVisualProfile))]
    public sealed class UnitVehicleVisualProfileEditor : UnityEditor.Editor
    {
        private const float PREVIEW_GAP = 1f;
        private const float HANDLE_SIZE_FACTOR = 0.09f;
        private const float PREVIEW_Z = 0f;

        private static readonly Color BODY_MOUNT_COLOR = new Color(0.95f, 0.2f, 0.18f, 1f);
        private static readonly Color TURRET_PIVOT_COLOR = new Color(0.1f, 0.65f, 1f, 1f);

        private UnitVehicleVisualProfile _profile;

        private void OnEnable()
        {
            _profile = target as UnitVehicleVisualProfile;
            SceneView.duringSceneGui += OnSceneGUI;
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= OnSceneGUI;
        }

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                "Для настройки точек выберите этот профиль и наведите Scene View на область с двумя предпросмотрами. " +
                "Красный маркер перемещается относительно изображения корпуса, голубой — относительно изображения башни.",
                MessageType.Info
            );

            if (_profile == null || !_profile.HasBody || !_profile.HasTurret)
            {
                EditorGUILayout.HelpBox(
                    "Для интерактивной настройки назначьте хотя бы один спрайт корпуса и один спрайт башни.",
                    MessageType.Warning
                );
                return;
            }

            if (GUILayout.Button("Показать предпросмотр в Scene View"))
            {
                Sprite bodySprite = GetFirstSprite(_profile.BodyFrames);
                Sprite turretSprite = GetFirstSprite(_profile.TurretFrames);

                if (bodySprite != null && turretSprite != null)
                {
                    float turretOriginX =
                        bodySprite.bounds.max.x - turretSprite.bounds.min.x + PREVIEW_GAP;

                    float minX = bodySprite.bounds.min.x;
                    float maxX = turretOriginX + turretSprite.bounds.max.x;
                    float minY = Mathf.Min(bodySprite.bounds.min.y, turretSprite.bounds.min.y);
                    float maxY = Mathf.Max(bodySprite.bounds.max.y, turretSprite.bounds.max.y);

                    float width = maxX - minX;
                    float height = maxY - minY;
                    Vector3 center = new Vector3(
                        (minX + maxX) * 0.5f,
                        (minY + maxY) * 0.5f,
                        PREVIEW_Z
                    );

                    SceneView sceneView = SceneView.lastActiveSceneView;
                    if (sceneView != null)
                    {
                        sceneView.LookAt(center, Quaternion.identity, Mathf.Max(width, height) * 1.5f, true);
                        sceneView.Repaint();
                    }
                }
            }
        }

        private void OnSceneGUI(SceneView sceneView)
        {
            if (_profile == null)
                return;

            Sprite bodySprite = GetFirstSprite(_profile.BodyFrames);
            Sprite turretSprite = GetFirstSprite(_profile.TurretFrames);

            if (bodySprite == null && turretSprite == null)
                return;

            Vector3 bodyOrigin = new Vector3(0f, 0f, PREVIEW_Z);
            Vector3 turretOrigin = bodyOrigin;

            if (bodySprite != null && turretSprite != null)
            {
                turretOrigin.x = bodyOrigin.x +
                    bodySprite.bounds.max.x -
                    turretSprite.bounds.min.x +
                    PREVIEW_GAP;
            }
            else if (bodySprite != null)
            {
                turretOrigin.x = bodyOrigin.x + bodySprite.bounds.size.x + PREVIEW_GAP;
            }

            DrawPreviews(bodySprite, bodyOrigin, turretSprite, turretOrigin);

            if (bodySprite != null)
            {
                DrawOffsetHandle(
                    bodySprite,
                    bodyOrigin,
                    "turretMountOffset",
                    "Крепление башни на корпусе",
                    BODY_MOUNT_COLOR
                );
            }

            if (turretSprite != null)
            {
                DrawOffsetHandle(
                    turretSprite,
                    turretOrigin,
                    "turretPivotOffset",
                    "Точка вращения башни",
                    TURRET_PIVOT_COLOR
                );
            }

            Handles.BeginGUI();
            GUILayout.BeginArea(new Rect(12f, 12f, 430f, 54f), EditorStyles.helpBox);
            GUILayout.Label("Настройка крепления башни", EditorStyles.boldLabel);
            GUILayout.Label("Красный — точка на корпусе. Голубой — точка на башне. Перетаскивайте маркеры в плоскости XY.");
            GUILayout.EndArea();
            Handles.EndGUI();
        }

        private void DrawOffsetHandle(
            Sprite sprite,
            Vector3 spriteOrigin,
            string propertyName,
            string handleLabel,
            Color color)
        {
            SerializedObject serializedProfile = new SerializedObject(_profile);
            serializedProfile.Update();

            SerializedProperty offsetProperty =
                serializedProfile.FindProperty(propertyName);

            if (offsetProperty == null)
                return;

            Vector3 imageCenter = spriteOrigin + (Vector3)sprite.bounds.center;
            Vector2 offset = offsetProperty.vector2Value;
            Vector3 handlePosition = imageCenter + new Vector3(offset.x, offset.y, 0f);

            float handleSize = HandleUtility.GetHandleSize(handlePosition) * HANDLE_SIZE_FACTOR;

            Handles.color = color;
            Handles.SphereHandleCap(
                0,
                handlePosition,
                Quaternion.identity,
                handleSize * 0.55f,
                EventType.Repaint
            );

            Handles.Label(
                handlePosition + Vector3.up * handleSize * 1.5f,
                handleLabel,
                EditorStyles.boldLabel
            );

            EditorGUI.BeginChangeCheck();
            Vector3 newHandlePosition = Handles.PositionHandle(
                handlePosition,
                Quaternion.identity
            );

            if (EditorGUI.EndChangeCheck())
            {
                newHandlePosition.z = handlePosition.z;

                Undo.RecordObject(_profile, "Перемещение точки крепления башни");
                offsetProperty.vector2Value = new Vector2(
                    newHandlePosition.x - imageCenter.x,
                    newHandlePosition.y - imageCenter.y
                );
                serializedProfile.ApplyModifiedProperties();
                EditorUtility.SetDirty(_profile);
            }
        }

        private static void DrawPreviews(
            Sprite bodySprite,
            Vector3 bodyOrigin,
            Sprite turretSprite,
            Vector3 turretOrigin)
        {
            Handles.BeginGUI();

            if (bodySprite != null)
                DrawSpriteTexture(bodySprite, bodyOrigin, "Корпус");

            if (turretSprite != null)
                DrawSpriteTexture(turretSprite, turretOrigin, "Башня");

            Handles.EndGUI();
        }

        private static void DrawSpriteTexture(
            Sprite sprite,
            Vector3 spriteOrigin,
            string label)
        {
            Bounds bounds = sprite.bounds;

            Vector3 bottomLeft = spriteOrigin + new Vector3(bounds.min.x, bounds.min.y, 0f);
            Vector3 topRight = spriteOrigin + new Vector3(bounds.max.x, bounds.max.y, 0f);

            Vector2 guiBottomLeft = HandleUtility.WorldToGUIPoint(bottomLeft);
            Vector2 guiTopRight = HandleUtility.WorldToGUIPoint(topRight);

            float left = Mathf.Min(guiBottomLeft.x, guiTopRight.x);
            float top = Mathf.Min(guiBottomLeft.y, guiTopRight.y);
            float width = Mathf.Abs(guiTopRight.x - guiBottomLeft.x);
            float height = Mathf.Abs(guiTopRight.y - guiBottomLeft.y);

            if (width < 2f || height < 2f)
                return;

            Rect destination = new Rect(left, top, width, height);

            try
            {
                Rect textureRect = sprite.textureRect;
                Rect uv = new Rect(
                    textureRect.x / sprite.texture.width,
                    textureRect.y / sprite.texture.height,
                    textureRect.width / sprite.texture.width,
                    textureRect.height / sprite.texture.height
                );

                GUI.color = Color.white;
                GUI.DrawTextureWithTexCoords(destination, sprite.texture, uv, true);
            }
            catch
            {
                EditorGUI.DrawRect(destination, new Color(0.35f, 0.35f, 0.35f, 0.65f));
                GUI.Label(destination, "Предпросмотр недоступен\nдля упакованного спрайта", EditorStyles.centeredGreyMiniLabel);
            }

            GUI.color = Color.white;
            GUI.Label(
                new Rect(destination.x, destination.yMax + 2f, 180f, 20f),
                label,
                EditorStyles.boldLabel
            );
        }

        private static Sprite GetFirstSprite(Sprite[] sprites)
        {
            if (sprites == null)
                return null;

            for (int i = 0; i < sprites.Length; i++)
            {
                if (sprites[i] != null)
                    return sprites[i];
            }

            return null;
        }
    }
}