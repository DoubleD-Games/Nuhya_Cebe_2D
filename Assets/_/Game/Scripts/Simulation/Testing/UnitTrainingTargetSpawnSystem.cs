using Unity.Entities;
using Unity.Mathematics;

using ModernWarfareRTS.Simulation.Units;

namespace ModernWarfareRTS.Simulation.Testing
{
    /// <summary>
    /// Создаёт неподвижную тестовую цель только в режиме TestLab.
    /// </summary>
    [UpdateInGroup(typeof(InitializationSystemGroup))]
    public partial struct UnitTrainingTargetSpawnSystem : ISystem
    {
        private EntityQuery _testLabQuery;
        private EntityQuery _targetQuery;

        public void OnCreate(ref SystemState state)
        {
            _testLabQuery = state.GetEntityQuery(
                ComponentType.ReadOnly<UnitTestLabModeTag>()
            );

            _targetQuery = state.GetEntityQuery(
                ComponentType.ReadOnly<UnitTrainingTargetTag>()
            );

            state.RequireForUpdate(_testLabQuery);
        }

        public void OnUpdate(ref SystemState state)
        {
            if (!_targetQuery.IsEmptyIgnoreFilter)
                return;

            Entity target = state.EntityManager.CreateEntity(
                typeof(UnitTrainingTargetTag),
                typeof(UnitTag),
                typeof(UnitPosition),
                typeof(UnitTeam),
                typeof(UnitHealth)
            );

            state.EntityManager.SetComponentData(
                target,
                new UnitPosition
                {
                    Value = new float2(0f, 0f)
                }
            );

            // Команда 1 — противник для стандартной синей команды 0.
            state.EntityManager.SetComponentData(
                target,
                new UnitTeam
                {
                    Value = 1
                }
            );

            // Большой запас здоровья позволяет многократно проверять попадания.
            state.EntityManager.SetComponentData(
                target,
                new UnitHealth
                {
                    Current = 1000000f,
                    Max = 1000000f
                }
            );
        }
    }
}
