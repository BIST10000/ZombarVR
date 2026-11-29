using UnityEngine;

namespace Zombar
{
    public static class CocktailRecipes
    {
        public static readonly string[] Names = {
            "Кровавый флип", "Гнилой сауэр", "Глазной хайбол",
            "Двойная кровь", "Красный взгляд", "Мясной удар",
            "Третий глаз", "Моргтини", "Последний ужин", "Споровый флип", "Костяной сауэр"
        };
        public static readonly Vector3Int[] Portions = {
            new Vector3Int(1,1,0), new Vector3Int(1,0,1), new Vector3Int(0,1,1),
            new Vector3Int(2,1,0), new Vector3Int(1,2,0), new Vector3Int(2,0,1),
            new Vector3Int(0,2,1), new Vector3Int(1,1,1), new Vector3Int(1,0,2), Vector3Int.right, Vector3Int.right
        };
        public static int Match(int blood, int eyes, int flesh, PropKind? extra = null)
        {
            var portions = new Vector3Int(blood, eyes, flesh);
            for (int i = 0; i < Portions.Length; i++)
                if (Portions[i] == portions && Extra(i) == extra) return i;
            return -1;
        }
        public static PropKind? Extra(int index) => index == 9 ? PropKind.Mushroom : index == 10 ? PropKind.FishBones : (PropKind?)null;
        public static string Formula(int index)
        {
            if (index < 0 || index >= Portions.Length) return "";
            var p = Portions[index];
            var parts = new System.Collections.Generic.List<string>(3);
            if (p.x > 0) parts.Add($"Кровь ×{p.x}");
            if (p.y > 0) parts.Add($"Глаз ×{p.y}");
            if (p.z > 0) parts.Add($"Плоть ×{p.z}");
            if (Extra(index).HasValue) parts.Add(index == 9 ? "Гриб ×1" : "Рыбьи кости ×1");
            return string.Join("  ·  ", parts);
        }
    }
}

