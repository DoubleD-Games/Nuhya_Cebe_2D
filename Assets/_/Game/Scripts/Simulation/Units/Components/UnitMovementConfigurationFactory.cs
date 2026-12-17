using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Создаёт начальные конфигурации движения для игровых моделей техники.
    /// </summary>
    public static class UnitMovementConfigurationFactory
    {
        public static UnitMovementType GetDefaultTypeForRole(UnitRole role)
        {
            switch (role)
            {
                case UnitRole.Infantry:
                    return UnitMovementType.Infantry;

                case UnitRole.Recon:
                case UnitRole.Support:
                    return UnitMovementType.Wheeled;

                case UnitRole.Armor:
                case UnitRole.InfantryFightingVehicle:
                case UnitRole.FireSupport:
                default:
                    return UnitMovementType.Tracked;
            }
        }

        public static UnitMovementConfiguration Create(
            UnitMovementType type,
            float maxForwardSpeed)
        {
            maxForwardSpeed = math.max(0f, maxForwardSpeed);

            switch (type)
            {
                case UnitMovementType.Wheeled:
                {
                    const float wheelBase = 2.8f;
                    const float maximumSteeringAngle = math.PI / 4f;
                    float minimumTurnRadius =
                        wheelBase / math.tan(maximumSteeringAngle);

                    return new UnitMovementConfiguration
                    {
                        Type = UnitMovementType.Wheeled,
                        MaxForwardSpeed = maxForwardSpeed,
                        MaxReverseSpeed = maxForwardSpeed * 0.35f,
                        Acceleration = 2.2f,
                        Braking = 3.2f,
                        MaxTurnRate = 0.45f,
                        MinTurnRadius = minimumTurnRadius,
                        WheelBase = wheelBase,
                        MaxSteeringAngle = maximumSteeringAngle,
                        CanPivotTurn = 0
                    };
                }

                case UnitMovementType.Infantry:
                    return new UnitMovementConfiguration
                    {
                        Type = UnitMovementType.Infantry,
                        MaxForwardSpeed = maxForwardSpeed,
                        MaxReverseSpeed = maxForwardSpeed * 0.65f,
                        Acceleration = 3.5f,
                        Braking = 4.5f,
                        MaxTurnRate = 4.5f,
                        MinTurnRadius = 0f,
                        WheelBase = 0f,
                        MaxSteeringAngle = 0f,
                        CanPivotTurn = 1
                    };

                case UnitMovementType.Tracked:
                default:
                    return new UnitMovementConfiguration
                    {
                        Type = UnitMovementType.Tracked,
                        MaxForwardSpeed = maxForwardSpeed,
                        MaxReverseSpeed = maxForwardSpeed * 0.45f,
                        Acceleration = 1.4f,
                        Braking = 2.2f,
                        MaxTurnRate = 1.1f,
                        MinTurnRadius = 0.75f,
                        WheelBase = 0f,
                        MaxSteeringAngle = 0f,
                        CanPivotTurn = 1
                    };
            }
        }

        public static float2 GetInitialHeading()
        {
            return new float2(1f, 0f);
        }
    }
}
