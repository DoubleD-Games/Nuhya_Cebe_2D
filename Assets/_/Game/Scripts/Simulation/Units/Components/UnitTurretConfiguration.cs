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

        // Смещение точки крепления относительно визуального центра корпуса.
        // X — вправо, Y — вперёд.
        public float2 MountOffset;

        // Смещение визуального центра корпуса относительно UnitPosition.
        // Учитывает BodyPivotOffset и центр выбранного спрайта корпуса.
        public float2 VisualCenterOffset;

        // Направление кадра корпуса, используемое для поворота точки крепления.
        // Передаётся визуализатором, чтобы игровая и графическая точки совпадали.
        public float2 MountHeading;
    }
}