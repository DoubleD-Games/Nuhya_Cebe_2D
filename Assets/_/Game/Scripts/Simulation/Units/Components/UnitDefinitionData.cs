using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Игровые характеристики одного профиля, перенесённые в ECS.
    /// </summary>
    public struct UnitDefinitionData : IBufferElementData
    {
        public int DefinitionId;
        public UnitRole Role;
        public int VisualProfileId;
        public float MaxHealth;
        public float DetectionRange;
        public UnitMovementConfiguration Movement;
        public float WeaponRange;
        public float DamageMultiplier;
        public float ReloadTime;
    }
}
