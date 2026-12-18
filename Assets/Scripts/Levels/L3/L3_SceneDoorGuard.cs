// SWE 305 House Arrest - Level 3
// Runtime safety guard placed on --- L3_MANAGERS --- (in its own file so Unity serializes its script GUID cleanly).
// 1) Disables duplicate stacked DoorControllers at the same doorway on the same floor.
// 2) Ensures every active interior DoorController in L3_Countermeasures is wrapped with L3_DoorAdapter.

using System.Collections.Generic;
using UnityEngine;

namespace HouseArrest.L3
{
    public class L3_SceneDoorGuard : MonoBehaviour
    {
        private void Awake()
        {
            var doors = FindObjectsByType<DoorController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var keptEntries = new List<(Transform root, Vector2 pos)>();

            foreach (var door in doors)
            {
                if (door == null) continue;
                door.enabled = false;

                // Front door exit is managed by L3_FrontDoorExit (double-lock / Mom backup key)
                if (door.gameObject.name.Contains("Door_Front"))
                {
                    door.ApplyDoorState();
                    continue;
                }

                // Deduplicate doors stacked at the exact same world coordinates on the SAME floor
                Transform floorRoot = door.transform.root;
                Vector2 pos = door.transform.position;
                bool isDuplicate = false;
                for (int i = 0; i < keptEntries.Count; i++)
                {
                    if (keptEntries[i].root == floorRoot && Vector2.SqrMagnitude(keptEntries[i].pos - pos) < 0.25f)
                    {
                        isDuplicate = true;
                        break;
                    }
                }

                if (isDuplicate)
                {
                    door.gameObject.SetActive(false);
                    continue;
                }

                keptEntries.Add((floorRoot, pos));
                if (door.GetComponent<L3_DoorAdapter>() == null)
                {
                    door.gameObject.AddComponent<L3_DoorAdapter>();
                }
            }
        }
    }
}
