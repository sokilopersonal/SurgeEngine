using System;
using System.Collections.Generic;
using SurgeEngine.Source.Code.Gameplay.CommonObjects.CameraObjects;

namespace SurgeEngine.Source.Code.Core.Character.CameraSystem
{
    public class CameraVolumeStack
    {
        private readonly List<ChangeVolumeCamera> _volumes = new();
        private ChangeVolumeCamera _lastTop;
        private bool _hasNotified;

        public int Count => _volumes.Count;
        public ChangeVolumeCamera Top => _volumes.Count > 0 ? _volumes[^1] : null;

        public event Action<ChangeVolumeCamera> OnTopChanged;

        private static int CompareVolumes(ChangeVolumeCamera a, ChangeVolumeCamera b)
        {
            int byPriority = a.Priority.CompareTo(b.Priority);
            return byPriority != 0 ? byPriority : a.GetInstanceID().CompareTo(b.GetInstanceID());
        }

        public void Register(ChangeVolumeCamera vol)
        {
            if (_volumes.Contains(vol) || !vol.Target) return;

            _volumes.Add(vol);
            _volumes.Sort(CompareVolumes);
            NotifyTopChanged();
        }

        public void Unregister(ChangeVolumeCamera vol)
        {
            if (!_volumes.Remove(vol)) return;

            _volumes.Sort(CompareVolumes);
            NotifyTopChanged();
        }

        public void Clear() => _volumes.Clear();

        private void NotifyTopChanged()
        {
            var top = Top;
            if (_hasNotified && top == _lastTop) return;
            _lastTop = top;
            _hasNotified = true;
            OnTopChanged?.Invoke(top);
        }

        public void ResetLastTop()
        {
            _lastTop = null;
            _hasNotified = false;
        }
    }
}