using System;
using System.Collections.Generic;
using Mothlight.Core;
using UnityEngine;

namespace Mothlight.Map
{
    public class LightTrailService : MonoBehaviour
    {
        [SerializeField] private SaveService saveService;
        [SerializeField] private LocationService location;
        [SerializeField] private LanternService lantern;

        [Tooltip("Через сколько метров ставится новая точка тропы.")]
        [SerializeField] private float pointSpacing = 12f;
        [SerializeField] private float maxStep = 80f;
        [SerializeField] private int maxPoints = 3000;
        [SerializeField] private float litRadius = 18f;

        private readonly List<GeoCoordinate> points = new();
        private GeoCoordinate last;
        private bool hasLast;
        private bool loaded;

        public event Action<GeoCoordinate> PointAdded;

        public IReadOnlyList<GeoCoordinate> Points
        {
            get
            {
                EnsureLoaded();
                return points;
            }
        }

        public float LitRadius => litRadius;

        private void OnEnable()
        {
            location.PositionChanged += OnPositionChanged;
        }

        private void OnDisable()
        {
            location.PositionChanged -= OnPositionChanged;
        }

        public bool IsLit(GeoCoordinate place)
        {
            EnsureLoaded();
            foreach (GeoCoordinate point in points)
            {
                if (place.DistanceTo(point) <= litRadius)
                {
                    return true;
                }
            }

            return false;
        }

        public void Clear()
        {
            points.Clear();
            hasLast = false;
            loaded = true;
        }

        private void EnsureLoaded()
        {
            if (loaded)
            {
                return;
            }

            loaded = true;
            foreach (TrailPoint saved in saveService.Trail)
            {
                points.Add(new GeoCoordinate(saved.lat, saved.lon));
            }
        }

        private void OnPositionChanged(GeoCoordinate position)
        {
            if (location.Status != LocationStatus.Running)
            {
                return;
            }

            EnsureLoaded();
            if (!hasLast)
            {
                hasLast = true;
                last = position;
                AddPoint(position);
                return;
            }

            double distance = position.DistanceTo(last);
            if (distance < pointSpacing)
            {
                return;
            }

            last = position;
            if (distance > maxStep)
            {
                return;
            }

            AddPoint(position);
            lantern.AddCharge((float)(distance / lantern.WalkMetersPerCharge));
        }

        public void AddPoint(GeoCoordinate position)
        {
            points.Add(position);
            if (points.Count > maxPoints)
            {
                points.RemoveRange(0, points.Count - maxPoints);
            }

            saveService.AddTrailPoint(position.Latitude, position.Longitude, maxPoints);
            PointAdded?.Invoke(position);
        }
    }
}
