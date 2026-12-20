using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using ModernWarfareRTS.Simulation.Units;

namespace ModernWarfareRTS.Presentation.Units
{
    /// <summary>
    /// Преобразует редактируемые игровые профили в данные, совместимые с ECS и Burst.
    /// </summary>
    public static class UnitDefinitionCatalogBuilder
    {
        public static void Build(
            UnitDefinition[] definitions,
            out List<UnitDefinitionData> catalog)
        {
            catalog = new List<UnitDefinitionData>();

            if (definitions == null)
                return;

            var usedIds = new HashSet<int>();

            for (int i = 0; i < definitions.Length; i++)
            {
                UnitDefinition definition = definitions[i];
                if (definition == null)
                    continue;

                if (!usedIds.Add(definition.DefinitionId))
                {
                    UnityEngine.Debug.LogError(
                        $"В каталоге игровых профилей обнаружен повторяющийся DefinitionId: {definition.DefinitionId}.",
                        definition
                    );
                    continue;
                }

                catalog.Add(new UnitDefinitionData
                {
                    DefinitionId = definition.DefinitionId,
                    Role = definition.Role,
                    VisualProfileId = definition.VisualProfileId,
                    MaxHealth = math.max(1f, definition.MaxHealth),
                    DetectionRange = math.max(0f, definition.DetectionRange),
                    Movement = new UnitMovementConfiguration
                    {
                        Type = definition.MovementType,
                        MaxForwardSpeed = math.max(0f, definition.MaxForwardSpeed),
                        MaxReverseSpeed = math.max(0f, definition.MaxReverseSpeed),
                        Acceleration = math.max(0f, definition.Acceleration),
                        Braking = math.max(0f, definition.Braking),
                        MaxTurnRate = math.radians(math.max(0f, definition.MaxTurnRateDegrees)),
                        MinTurnRadius = math.max(0f, definition.MinTurnRadius),
                        WheelBase = math.max(0f, definition.WheelBase),
                        MaxSteeringAngle = math.radians(
                            math.clamp(definition.MaxSteeringAngleDegrees, 0f, 89f)),
                        CanPivotTurn = (byte)(definition.CanPivotTurn ? 1 : 0)
                    },
                    WeaponRange = math.max(0f, definition.WeaponRange),
                    DamageMultiplier = math.max(0f, definition.DamageMultiplier),
                    ReloadTime = math.max(0.01f, definition.ReloadTime)
                });
            }
        }
    }
}