using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Параметры поворота башни и её локального положения на корпусе.
    /// </summary>
    public struct UnitTurretConfiguration : IComponentData
    {
        // Максимальная угловая скорость башни в радианах в секунду.
        public float MaxTurnSpeed;

        // Смещение точки вращения башни в локальных координатах корпуса.
        // X — вправо, Y — вперёд.
        public float2 MountOffset;
    }
}