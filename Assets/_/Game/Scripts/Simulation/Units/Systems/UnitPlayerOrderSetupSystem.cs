using Unity.Collections;
using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    public partial struct UnitPlayerOrderSetupSystem : ISystem
    {
        private EntityQuery _unitsWithoutOrder;
        private EntityQuery _unitsWithoutAttackTargetOrder;
        private EntityQuery _unitsWithoutMovementIntent;

        public void OnCreate(ref SystemState state)
        {
            _unitsWithoutOrder = state.GetEntityQuery(
                ComponentType.ReadOnly<UnitTag>(),
                ComponentType.Exclude<UnitPlayerOrder>()
            );

            _unitsWithoutAttackTargetOrder = state.GetEntityQuery(
                ComponentType.ReadOnly<UnitTag>(),
                ComponentType.Exclude<UnitAttackTargetOrder>()
            );

            _unitsWithoutMovementIntent = state.GetEntityQuery(
                ComponentType.ReadOnly<UnitTag>(),
                ComponentType.Exclude<UnitMovementIntent>()
            );
        }

        public void OnUpdate(ref SystemState state)
        {
            var ecbSingleton =
                SystemAPI.GetSingleton<
                    EndSimulationEntityCommandBufferSystem.Singleton
                >();

            var commandBuffer =
                ecbSingleton.CreateCommandBuffer(state.WorldUnmanaged);

            using NativeArray<Entity> entitiesWithoutOrder =
                _unitsWithoutOrder.ToEntityArray(Allocator.Temp);

            for (int i = 0; i < entitiesWithoutOrder.Length; i++)
            {
                commandBuffer.AddComponent(
                    entitiesWithoutOrder[i],
                    new UnitPlayerOrder
                    {
                        Destination = default,
                        OrderType = UnitPlayerOrderType.Move,
                        HasMoveOrder = 0,
                        IsSelected = 0
                    }
                );
            }

            using NativeArray<Entity> entitiesWithoutAttackOrder =
                _unitsWithoutAttackTargetOrder.ToEntityArray(Allocator.Temp);

            for (int i = 0; i < entitiesWithoutAttackOrder.Length; i++)
            {
                commandBuffer.AddComponent(
                    entitiesWithoutAttackOrder[i],
                    new UnitAttackTargetOrder
                    {
                        Target = Entity.Null,
                        HasTarget = 0
                    }
                );
            }

            using NativeArray<Entity> entitiesWithoutMovementIntent =
                _unitsWithoutMovementIntent.ToEntityArray(Allocator.Temp);

            for (int i = 0; i < entitiesWithoutMovementIntent.Length; i++)
            {
                commandBuffer.AddComponent(
                    entitiesWithoutMovementIntent[i],
                    new UnitMovementIntent
                    {
                        Direction = Unity.Mathematics.float2.zero,
                        Priority = UnitMovementIntent.PriorityNone
                    }
                );
            }
        }
    }
}
