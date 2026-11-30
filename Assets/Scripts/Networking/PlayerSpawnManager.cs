using UnityEngine;

namespace NetcodeExperimenting.Networking
{
    /// <summary>
    /// Manages player spawn points to prevent players from spawning on top of each other.
    /// Attach this to an empty GameObject in your scene or add it to your GameManager.
    /// </summary>
    public class PlayerSpawnManager : MonoBehaviour
    {
        [Header("Spawn Points")]
        [SerializeField] private Transform[] spawnPoints;

        private int nextSpawnIndex = 0;

        public Vector3 GetNextSpawnPosition()
        {
            if (spawnPoints == null || spawnPoints.Length == 0)
            {
                Debug.LogWarning("[PlayerSpawnManager] No spawn points defined! Using default position (0, 1, 0)");
                return new Vector3(0, 1, 0);
            }

            Vector3 spawnPos = spawnPoints[nextSpawnIndex].position;
            nextSpawnIndex = (nextSpawnIndex + 1) % spawnPoints.Length;

            Debug.Log($"[PlayerSpawnManager] Spawning player at: {spawnPos} (index: {nextSpawnIndex - 1})");
            return spawnPos;
        }

        public Vector3 GetSpawnPositionByIndex(int index)
        {
            if (spawnPoints == null || spawnPoints.Length == 0)
            {
                Debug.LogWarning("[PlayerSpawnManager] No spawn points defined!");
                return new Vector3(0, 1, 0);
            }

            return spawnPoints[index % spawnPoints.Length].position;
        }

        // Optional: Visualize spawn points in the editor
        private void OnDrawGizmos()
        {
            if (spawnPoints == null) return;

            for (int i = 0; i < spawnPoints.Length; i++)
            {
                if (spawnPoints[i] != null)
                {
                    Gizmos.color = Color.green;
                    Gizmos.DrawWireSphere(spawnPoints[i].position, 0.5f);
                    Gizmos.DrawLine(spawnPoints[i].position, spawnPoints[i].position + Vector3.up);
                }
            }
        }
    }
}
