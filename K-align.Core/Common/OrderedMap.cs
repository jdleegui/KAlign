using System.Collections.Generic;

namespace KAlign.Core.Common
{
    /// <summary>삽입 순서를 보장하는 사전(원본 Dictionary 열거 순서에 의존하던 부분을 명시화).</summary>
    public class OrderedMap<T>
    {
        private readonly Dictionary<string, T> _map = new Dictionary<string, T>();
        private readonly List<string> _keys = new List<string>();

        public int Count { get { return _keys.Count; } }
        public IReadOnlyList<string> Keys { get { return _keys; } }

        public bool ContainsKey(string key) { return key != null && _map.ContainsKey(key); }

        public T this[string key]
        {
            get { return _map[key]; }
        }

        public bool TryGet(string key, out T value)
        {
            if (key == null) { value = default(T); return false; }
            return _map.TryGetValue(key, out value);
        }

        public void Add(string key, T value)
        {
            if (_map.ContainsKey(key)) throw new System.ArgumentException("중복된 키: " + key);
            _map.Add(key, value);
            _keys.Add(key);
        }

        public void Clear() { _map.Clear(); _keys.Clear(); }

        public IEnumerable<KeyValuePair<string, T>> Pairs
        {
            get { foreach (string k in _keys) yield return new KeyValuePair<string, T>(k, _map[k]); }
        }

        public IEnumerable<T> Values
        {
            get { foreach (string k in _keys) yield return _map[k]; }
        }
    }
}
