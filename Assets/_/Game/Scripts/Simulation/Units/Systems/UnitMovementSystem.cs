using Unity.Burst;
using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    // Система управления движением юнитов.
    [BurstCompile]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateBefore(typeof(SpatialGridSystem))]
    public partial struct UnitMovementSystem : ISystem
    {
        public void OnCreate(ref SystemState state)
        {
            // Обновляем систему только при наличии игровых юнитов.
            state.RequireForUpdate<UnitTag>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Сохраняем зависимость Job, чтобы следующие системы
            // дождались завершения обновления позиций юнитов.
            state.Dependency = new UnitMovementJob
            {
                DeltaTime = SystemAPI.Time.DeltaTime
            }.ScheduleParallel(state.Dependency);
        }
    }
}