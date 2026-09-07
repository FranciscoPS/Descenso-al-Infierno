using System;
using System.Collections.Generic;

namespace DescensoCartas3D.Combat
{
    public sealed class CombatInventory
    {
        private readonly Dictionary<CombatItemKind, int> _uses = new Dictionary<CombatItemKind, int>();
        private readonly List<CombatItemKind> _items = new List<CombatItemKind>();

        public event Action Changed;
        public IReadOnlyList<CombatItemKind> Items => _items;

        public int GetUses(CombatItemKind kind)
            => _uses.TryGetValue(kind, out int count) ? count : 0;

        public void Clear()
        {
            if (_uses.Count == 0) return;
            _uses.Clear();
            _items.Clear();
            Changed?.Invoke();
        }

        public void Add(CombatItemDefinition definition)
        {
            if (definition == null) return;
            Add(definition.Kind, definition.StartingUses);
        }

        public void Add(CombatItemKind kind, int amount = 1)
        {
            if (amount <= 0) return;
            bool isNewItem = !_uses.TryGetValue(kind, out int current);
            _uses[kind] = current + amount;
            if (isNewItem) _items.Add(kind);
            Changed?.Invoke();
        }

        public bool TryConsume(CombatItemKind kind)
        {
            if (!_uses.TryGetValue(kind, out int current) || current <= 0) return false;
            if (current == 1)
            {
                _uses.Remove(kind);
                _items.Remove(kind);
            }
            else
            {
                _uses[kind] = current - 1;
            }
            Changed?.Invoke();
            return true;
        }
    }
}
