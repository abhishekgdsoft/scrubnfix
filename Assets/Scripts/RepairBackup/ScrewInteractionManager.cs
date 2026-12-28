using System;
using System.Collections.Generic;
using UnityEngine;

namespace CrazyRepair.RepairBackup
{
    /// <summary>
    /// Tracks all ScrewInteractable objects on a gadget, maps ScrewInteractionZones to screws,
    /// reports counter progress (e.g. 1/4..4/4), and notifies when all screws are removed or reinstalled.
    /// </summary>
    public class ScrewInteractionManager : MonoBehaviour
    {
        private readonly List<ScrewInteractable> screws = new List<ScrewInteractable>();
        private readonly Dictionary<ScrewInteractionZone, ScrewInteractable> zoneMap = new Dictionary<ScrewInteractionZone, ScrewInteractable>();

        public int TotalScrews => screws.Count;
        public int RemovedCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < screws.Count; i++)
                    if (screws[i].State == ScrewInteractable.ScrewState.InBowl) c++;
                return c;
            }
        }
        public int ReinstalledCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < screws.Count; i++)
                    if (screws[i].State == ScrewInteractable.ScrewState.Installed) c++;
                return c;
            }
        }
        public bool AllScrewsRemoved => screws.Count > 0 && RemovedCount == screws.Count;
        public bool AllScrewsReinstalled => screws.Count > 0 && ReinstalledCount == screws.Count;

        public event Action<int, int> OnScrewRemovedProgress;
        public event Action OnAllScrewsRemoved;
        public event Action<int, int> OnScrewReinstalledProgress;
        public event Action OnAllScrewsReinstalled;

        public void RegisterScrewsFromHierarchy(Transform gadgetRoot, MatPlacementManager matManager)
        {
            screws.Clear();
            zoneMap.Clear();

            ScrewInteractionZone[] zones = gadgetRoot.GetComponentsInChildren<ScrewInteractionZone>(true);
            for (int i = 0; i < zones.Length; i++)
            {
                ScrewInteractionZone zone = zones[i];
                Transform screwTf = zone.transform.parent;
                if (screwTf == null) continue;

                ScrewInteractable screw = screwTf.GetComponent<ScrewInteractable>();
                if (screw == null) screw = screwTf.gameObject.AddComponent<ScrewInteractable>();

                screw.Initialize(i, zone.transform, matManager);
                screw.OnScrewRemoved -= HandleScrewRemoved;
                screw.OnScrewRemoved += HandleScrewRemoved;
                screw.OnScrewReinstalled -= HandleScrewReinstalled;
                screw.OnScrewReinstalled += HandleScrewReinstalled;

                screws.Add(screw);
                zoneMap[zone] = screw;
            }
        }

        public ScrewInteractable GetScrewForZone(ScrewInteractionZone zone)
        {
            if (zone == null) return null;
            zoneMap.TryGetValue(zone, out ScrewInteractable screw);
            return screw;
        }

        public ScrewInteractable FindNearestScrewInRange(Vector3 worldPos, float maxRadius, bool isReinstallMode)
        {
            ScrewInteractable best = null;
            float bestDist = maxRadius;
            for (int i = 0; i < screws.Count; i++)
            {
                ScrewInteractable s = screws[i];
                if (s == null) continue;
                if (isReinstallMode && s.State != ScrewInteractable.ScrewState.InBowl) continue;
                if (!isReinstallMode && s.State != ScrewInteractable.ScrewState.Installed) continue;

                Vector3 holePos = s.HoleZoneTransform != null ? s.HoleZoneTransform.position : s.GetScrewCenterWorld();
                float dx = worldPos.x - holePos.x;
                float dz = worldPos.z - holePos.z;
                float dy = Mathf.Abs(worldPos.y - holePos.y);
                float xzDist = Mathf.Sqrt(dx * dx + dz * dz);
                float dist3D = Vector3.Distance(worldPos, holePos);
                float effectiveDist = dy <= maxRadius * 3.0f ? Mathf.Min(dist3D, xzDist) : dist3D;
                if (effectiveDist <= bestDist)
                {
                    bestDist = effectiveDist;
                    best = s;
                }
            }
            return best;
        }

        public Transform FindFirstPendingHoleTransform(bool isReinstallMode)
        {
            for (int i = 0; i < screws.Count; i++)
            {
                ScrewInteractable s = screws[i];
                if (s == null) continue;
                if (isReinstallMode && s.State == ScrewInteractable.ScrewState.InBowl)
                    return s.HoleZoneTransform != null ? s.HoleZoneTransform : s.transform;
                if (!isReinstallMode && s.State == ScrewInteractable.ScrewState.Installed)
                    return s.HoleZoneTransform != null ? s.HoleZoneTransform : s.transform;
            }
            return null;
        }

        private void HandleScrewRemoved(ScrewInteractable _)
        {
            int removed = RemovedCount;
            OnScrewRemovedProgress?.Invoke(removed, TotalScrews);
            if (AllScrewsRemoved) OnAllScrewsRemoved?.Invoke();
        }

        private void HandleScrewReinstalled(ScrewInteractable _)
        {
            int installed = ReinstalledCount;
            OnScrewReinstalledProgress?.Invoke(installed, TotalScrews);
            if (AllScrewsReinstalled) OnAllScrewsReinstalled?.Invoke();
        }
    }
}
