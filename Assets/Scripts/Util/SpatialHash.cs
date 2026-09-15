// -----------------------------------------------------------------------------
//  SpatialHash.cs — keeps player/agent look ups fast.  Instead of comparing
//  every player with every other player (22x22 = 484 checks * several queries
//  per frame) we dump them into a coarse grid and only test the neighbouring
//  cells.  This is what lets us run 22 thinking AI players every frame.
// -----------------------------------------------------------------------------
using System.Collections.Generic;
using UnityEngine;

namespace FootballLife.Util
{
    public class SpatialHash<T>
    {
        private readonly float cellSize;
        private readonly Dictionary<long, List<T>> cells = new Dictionary<long, List<T>>(256);
        private readonly List<T> queryBuffer = new List<T>(64);

        public SpatialHash(float cellSize)
        {
            this.cellSize = Mathf.Max(0.5f, cellSize);
        }

        private static long Key(int x, int z)
        {
            return ((long)x << 32) ^ (uint)z;
        }

        public void Clear()
        {
            foreach (var kv in cells) kv.Value.Clear();
        }

        public void Insert(Vector3 pos, T item)
        {
            int cx = Mathf.FloorToInt(pos.x / cellSize);
            int cz = Mathf.FloorToInt(pos.z / cellSize);
            long k = Key(cx, cz);
            List<T> list;
            if (!cells.TryGetValue(k, out list))
            {
                list = new List<T>(8);
                cells[k] = list;
            }
            list.Add(item);
        }

        /// <summary>All items within 'radius' of 'center' (exact distance filter applied by caller).</summary>
        public List<T> Query(Vector3 center, float radius)
        {
            queryBuffer.Clear();
            int minX = Mathf.FloorToInt((center.x - radius) / cellSize);
            int maxX = Mathf.FloorToInt((center.x + radius) / cellSize);
            int minZ = Mathf.FloorToInt((center.z - radius) / cellSize);
            int maxZ = Mathf.FloorToInt((center.z + radius) / cellSize);
            for (int x = minX; x <= maxX; x++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    List<T> list;
                    if (cells.TryGetValue(Key(x, z), out list))
                    {
                        for (int i = 0; i < list.Count; i++) queryBuffer.Add(list[i]);
                    }
                }
            }
            return queryBuffer;
        }
    }
}
