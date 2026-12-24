#nullable enable
using UnityEngine;

namespace GmToUnity.Runtime
{
    /// <summary>
    /// Lightweight MonoBehaviour base class providing GameMaker-style lifecycle hooks,
    /// alarms, kinematics, and 2D collision helpers for transpiled GML object scripts.
    /// Compatible with Unity 2022.3 LTS and Unity 6+.
    /// </summary>
    public abstract class GmBehaviour : MonoBehaviour
    {
        protected SpriteRenderer? SpriteRendererComponent;
        protected Rigidbody2D? Rigidbody2DComponent;
        protected Collider2D? Collider2DComponent;

        [Header("GMS2 Object Flags")]
        public bool solid;
        public bool persistent;

        [SerializeField]
        private bool _visible = true;

        public bool visible
        {
            get => _visible;
            set
            {
                _visible = value;
                if (SpriteRendererComponent != null)
                {
                    SpriteRendererComponent.enabled = value;
                }
            }
        }

        [Header("GMS2 Motion & Transform")]
        public float hspeed;
        public float vspeed;
        public float speed;
        public float direction;
        public float gravity;
        public float gravity_direction = 270f;
        public int depth;

        [Header("GMS2 Sprite State")]
        public float image_index;
        public float image_speed = 1f;
        public float image_alpha = 1f;

        /// <summary>
        /// 12 GMS2 alarms measured in frames (60 FPS baseline). Set alarm[i] >= 0 to arm; -1 is inactive.
        /// </summary>
        public float[] alarm { get; } = { -1f, -1f, -1f, -1f, -1f, -1f, -1f, -1f, -1f, -1f, -1f, -1f };

        public float x
        {
            get => transform.position.x;
            set
            {
                var pos = transform.position;
                transform.position = new Vector3(value, pos.y, pos.z);
            }
        }

        public float y
        {
            get => transform.position.y;
            set
            {
                var pos = transform.position;
                transform.position = new Vector3(pos.x, value, pos.z);
            }
        }

        public float image_xscale
        {
            get => transform.localScale.x;
            set
            {
                var scale = transform.localScale;
                transform.localScale = new Vector3(value, scale.y, scale.z);
            }
        }

        public float image_yscale
        {
            get => transform.localScale.y;
            set
            {
                var scale = transform.localScale;
                transform.localScale = new Vector3(scale.x, value, scale.z);
            }
        }

        public float image_angle
        {
            get => transform.eulerAngles.z;
            set
            {
                var angles = transform.eulerAngles;
                transform.eulerAngles = new Vector3(angles.x, angles.y, value);
            }
        }

        protected virtual void Awake()
        {
            SpriteRendererComponent = GetComponent<SpriteRenderer>();
            Rigidbody2DComponent = GetComponent<Rigidbody2D>();
            Collider2DComponent = GetComponent<Collider2D>();

            if (SpriteRendererComponent != null)
            {
                SpriteRendererComponent.enabled = _visible;
            }

            if (persistent)
            {
                UnityEngine.Object.DontDestroyOnLoad(gameObject);
            }
        }

        protected virtual void Start()
        {
            OnCreate();
        }

        protected virtual void Update()
        {
            TickAlarms();
            OnBeginStep();
            OnStep();
            ApplySimpleKinematics();
            OnEndStep();
        }

        protected virtual void OnDestroy()
        {
            OnDestroyEvent();
        }

        protected virtual void OnCollisionEnter2D(Collision2D collision)
        {
            var other = collision.gameObject.GetComponent<GmBehaviour>();
            if (other != null)
            {
                OnGmCollision(other);
            }
        }

        protected virtual void OnTriggerEnter2D(Collider2D otherCollider)
        {
            var other = otherCollider.GetComponent<GmBehaviour>();
            if (other != null)
            {
                OnGmCollision(other);
            }
        }

        protected virtual void OnCreate() { }
        protected virtual void OnBeginStep() { }
        protected virtual void OnStep() { }
        protected virtual void OnEndStep() { }
        protected virtual void OnAlarm(int index) { }
        protected virtual void OnDestroyEvent() { }
        protected virtual void OnGmCollision(GmBehaviour other) { }

        public void SetVelocity(Vector2 velocity)
        {
            if (Rigidbody2DComponent == null)
            {
                return;
            }

#if UNITY_6000_0_OR_NEWER
            Rigidbody2DComponent.linearVelocity = velocity;
#else
            Rigidbody2DComponent.velocity = velocity;
#endif
        }

        public Vector2 GetVelocity()
        {
            if (Rigidbody2DComponent == null)
            {
                return Vector2.zero;
            }

#if UNITY_6000_0_OR_NEWER
            return Rigidbody2DComponent.linearVelocity;
#else
            return Rigidbody2DComponent.velocity;
#endif
        }

        public bool PlaceMeeting<T>(float targetX, float targetY) where T : Component
        {
            var size = Collider2DComponent != null
                ? (Vector2)Collider2DComponent.bounds.size
                : new Vector2(0.9f, 0.9f);

            var hits = Physics2D.OverlapBoxAll(new Vector2(targetX, targetY), size * 0.95f, image_angle);
            foreach (var hit in hits)
            {
                if (hit != null && hit.gameObject != gameObject && hit.GetComponent<T>() != null)
                {
                    return true;
                }
            }

            return false;
        }

        public T InstanceCreateLayer<T>(float spawnX, float spawnY, string layerName = "Instances") where T : GmBehaviour
        {
            GameObject go;
            if (GmRuntime.TryGetPrefab<T>(out var prefab) && prefab != null)
            {
                go = UnityEngine.Object.Instantiate(prefab, new Vector3(spawnX, spawnY, 0f), Quaternion.identity);
                go.name = typeof(T).Name;
                var existingSr = go.GetComponent<SpriteRenderer>();
                if (existingSr != null && !string.IsNullOrEmpty(layerName))
                {
                    existingSr.sortingLayerName = layerName;
                }

                var existingInstance = go.GetComponent<T>();
                return existingInstance != null ? existingInstance : go.AddComponent<T>();
            }

            go = new GameObject(typeof(T).Name);
            go.transform.position = new Vector3(spawnX, spawnY, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = layerName;
            return go.AddComponent<T>();
        }

        public T InstanceCreateDepth<T>(float spawnX, float spawnY, int targetDepth) where T : GmBehaviour
        {
            GameObject go;
            if (GmRuntime.TryGetPrefab<T>(out var prefab) && prefab != null)
            {
                go = UnityEngine.Object.Instantiate(prefab, new Vector3(spawnX, spawnY, 0f), Quaternion.identity);
                go.name = typeof(T).Name;
                var existingSr = go.GetComponent<SpriteRenderer>();
                if (existingSr != null)
                {
                    existingSr.sortingOrder = -targetDepth;
                }

                var existingInstance = go.GetComponent<T>();
                if (existingInstance == null)
                {
                    existingInstance = go.AddComponent<T>();
                }

                existingInstance.depth = targetDepth;
                return existingInstance;
            }

            go = new GameObject(typeof(T).Name);
            go.transform.position = new Vector3(spawnX, spawnY, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = -targetDepth;
            var instance = go.AddComponent<T>();
            instance.depth = targetDepth;
            return instance;
        }

        public void InstanceDestroy()
        {
            UnityEngine.Object.Destroy(gameObject);
        }

        public float DistanceToPoint(float targetX, float targetY) =>
            GmRuntime.PointDistance(x, y, targetX, targetY);

        public float DistanceToObject(GmBehaviour? other)
        {
            if (other == null)
            {
                return float.PositiveInfinity;
            }

            return GmRuntime.PointDistance(x, y, other.x, other.y);
        }

        public float DistanceToObject<T>() where T : GmBehaviour
        {
#if UNITY_6000_0_OR_NEWER
            var candidates = UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None);
#else
            var candidates = UnityEngine.Object.FindObjectsOfType<T>();
#endif
            var bestDist = float.PositiveInfinity;
            foreach (var candidate in candidates)
            {
                if (candidate == null || ReferenceEquals(candidate, this))
                {
                    continue;
                }

                var dist = GmRuntime.PointDistance(x, y, candidate.x, candidate.y);
                if (dist < bestDist)
                {
                    bestDist = dist;
                }
            }

            return bestDist;
        }

        public void MoveTowardsPoint(float targetX, float targetY, float moveSpeed)
        {
            var dx = targetX - x;
            var dy = targetY - y;
            if (Mathf.Abs(dx) < 0.0001f && Mathf.Abs(dy) < 0.0001f)
            {
                speed = 0f;
                hspeed = 0f;
                vspeed = 0f;
                return;
            }

            var dir = GmRuntime.PointDirection(x, y, targetX, targetY);
            MotionSet(dir, moveSpeed);
        }

        public void MotionSet(float dirDeg, float spd)
        {
            direction = (dirDeg % 360f + 360f) % 360f;
            speed = spd;
            hspeed = GmRuntime.LengthDirX(spd, direction);
            vspeed = GmRuntime.LengthDirY(spd, direction);
        }

        public void MotionAdd(float dirDeg, float spd)
        {
            hspeed += GmRuntime.LengthDirX(spd, dirDeg);
            vspeed += GmRuntime.LengthDirY(spd, dirDeg);
            speed = Mathf.Sqrt((hspeed * hspeed) + (vspeed * vspeed));
            if (speed > 0.0001f)
            {
                direction = GmRuntime.PointDirection(0f, 0f, hspeed, vspeed);
            }
        }

        protected virtual void DrawSelf()
        {
            if (SpriteRendererComponent != null)
            {
                var c = SpriteRendererComponent.color;
                SpriteRendererComponent.color = new Color(c.r, c.g, c.b, Mathf.Clamp01(image_alpha));
                SpriteRendererComponent.enabled = _visible;
            }
        }

        private void TickAlarms()
        {
            var frameStep = Time.deltaTime * 60f;
            for (var i = 0; i < alarm.Length; i++)
            {
                if (alarm[i] < 0f)
                {
                    continue;
                }

                alarm[i] -= frameStep;
                if (alarm[i] <= 0f)
                {
                    alarm[i] = -1f;
                    OnAlarm(i);
                }
            }
        }

        private void ApplySimpleKinematics()
        {
            if (gravity != 0f)
            {
                var rad = gravity_direction * Mathf.Deg2Rad;
                var step = Time.deltaTime * 60f;
                hspeed += Mathf.Cos(rad) * gravity * step;
                vspeed += Mathf.Sin(rad) * gravity * step;
            }

            if (hspeed != 0f || vspeed != 0f)
            {
                var step = Time.deltaTime * 60f;
                transform.position += new Vector3(hspeed * step, vspeed * step, 0f);
            }
        }
    }
}
