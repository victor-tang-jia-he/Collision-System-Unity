/// <summary>
/// CoreSystem is the central singleton of the game lifecycle, responsible for:
/// - Managing global services (called Managers) and registering them at runtime
/// - Providing typed access to registered services
/// - Triggering events when services become available
/// - Persisting across scenes (DontDestroyOnLoad)
/// Also known as ServiceLocator pattern. (Note : Less optimized xD)
/// Manager<T> is a base class for core services, enabling:
/// - Automatic registration with CoreSystem upon initialization
/// - Safe and generic access patterns
/// - Scene-independent logic injection and dependency handling
/// </summary>

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace KawaiiCollider
{
    // Class of all Manager and auto set them after CoreSystem and before all other GameObject
    public abstract class Manager<T> : MonoBehaviour where T : class
    {
        protected static CoreSystem Core => CoreSystem.Instance;

        protected virtual void Awake()
        {
            if (this is not T self)
            {
                Debug.LogError($"{GetType().Name} should herite from Manager <{GetType().Name}> (T = {typeof(T).Name}).", this);
                enabled = false;
                return;
            }

            if (!CoreSystem.Instance.RegisterService(self))
            {
                Debug.LogError($"Manager duplicate : {typeof(T)}.", this);
                Destroy(gameObject);
                return;
            }

            transform.SetParent(CoreSystem.Instance.transform, false);
            OnRegistered();
        }

        protected virtual void OnDestroy()
        {
            if (this is T self)
                CoreSystem.Instance.UnregisterService(self);
        }

        protected virtual void OnRegistered() { }
    }

    public class CoreSystem : MonoBehaviour
    {
        static CoreSystem _instance;
        static bool _quitting;

        public static CoreSystem Instance
        {
            get
            {
                if (_instance == null && !_quitting) CreateInstance();
                return _instance;
            }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _instance = null;
            _quitting = false;
        }

        static void CreateInstance()
        {
            GameObject go = new GameObject("[CoreSystem]");
            _instance = go.AddComponent<CoreSystem>();
            DontDestroyOnLoad(go);
        }

        void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
            DontDestroyOnLoad(gameObject);
        }

        void OnApplicationQuit() => _quitting = true;

        readonly Dictionary<Type, object> _services = new();
        public event Action<Type> ServiceRegistered;

        public bool RegisterService<T>(T service) where T : class
        {
            if (service == null)
            {
                Debug.LogError($"[Core] service null : {typeof(T)}", this);
                return false;
            }

            if (_services.ContainsKey(typeof(T)))
            {
                Debug.LogError($"[Core] {typeof(T)} already registered.", this);
                return false;
            }

            _services.Add(typeof(T), service);
            ServiceRegistered?.Invoke(typeof(T));
            return true;
        }

        public bool UnregisterService<T>(T service) where T : class
        {
            if (!_services.TryGetValue(typeof(T), out object found)) return false;
            if (!ReferenceEquals(found, service)) return false;

            _services.Remove(typeof(T));
            return true;
        }

        public bool TryGetService<T>(out T service) where T : class
        {
            if (_services.TryGetValue(typeof(T), out object found))
            {
                service = found as T;
                return service != null;
            }

            service = null;
            return false;
        }

        public T GetService<T>() where T : class
        {
            if (TryGetService<T>(out T service)) return service;

            Debug.LogError($"[Core] service unknown : {typeof(T)}", this);
            return null;
        }
    }
}