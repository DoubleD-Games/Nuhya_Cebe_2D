using Unity.Collections;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Бинарная min-heap очередь для узлов Hybrid A*.
    /// </summary>
    internal static class UnitHybridAStarOpenSet
    {
        public static void Push(
            NativeList<int> openSet,
            NativeList<UnitHybridAStarNode> nodes,
            int nodeIndex)
        {
            openSet.Add(nodeIndex);

            int index = openSet.Length - 1;

            while (index > 0)
            {
                int parentIndex = (index - 1) / 2;

                int currentNodeIndex = openSet[index];
                int parentNodeIndex = openSet[parentIndex];

                if (nodes[parentNodeIndex].EstimatedTotalCost <=
                    nodes[currentNodeIndex].EstimatedTotalCost)
                {
                    break;
                }

                openSet[index] = parentNodeIndex;
                openSet[parentIndex] = currentNodeIndex;
                index = parentIndex;
            }
        }

        public static int PopMinimum(
            NativeList<int> openSet,
            NativeList<UnitHybridAStarNode> nodes)
        {
            int result = openSet[0];
            int lastIndex = openSet.Length - 1;
            int lastNodeIndex = openSet[lastIndex];

            openSet.RemoveAtSwapBack(lastIndex);

            if (openSet.Length == 0)
                return result;

            openSet[0] = lastNodeIndex;

            int index = 0;

            while (true)
            {
                int leftChild = index * 2 + 1;
                int rightChild = leftChild + 1;
                int smallest = index;

                if (leftChild < openSet.Length &&
                    nodes[openSet[leftChild]].EstimatedTotalCost <
                    nodes[openSet[smallest]].EstimatedTotalCost)
                {
                    smallest = leftChild;
                }

                if (rightChild < openSet.Length &&
                    nodes[openSet[rightChild]].EstimatedTotalCost <
                    nodes[openSet[smallest]].EstimatedTotalCost)
                {
                    smallest = rightChild;
                }

                if (smallest == index)
                    break;

                int temporary = openSet[index];
                openSet[index] = openSet[smallest];
                openSet[smallest] = temporary;
                index = smallest;
            }

            return result;
        }
    }
}