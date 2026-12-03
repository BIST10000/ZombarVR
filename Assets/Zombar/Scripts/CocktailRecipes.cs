using UnityEngine;

namespace Zombar
{
    public static class CocktailRecipes
    {
        public static readonly string[] Names = {
            "Кровавый филипп", "Гнилой гарик", "Глазной белбол",
            "Двойное затопление", "Красный телифон", "Мясной удав",
            "Третий этот", "MOGGтини", "Последний obed", "Споры грибов", "Костяной хитман"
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

        private static readonly string[] Formulas = BuildFormulas();

        private static string[] BuildFormulas()
        {
            var formulas = new string[Portions.Length];
            for (int i = 0; i < formulas.Length; i++) formulas[i] = BuildFormula(i);
            return formulas;
        }

        public static string Formula(int index)
        {
            return index >= 0 && index < Formulas.Length ? Formulas[index] : "";
        }

        private static string BuildFormula(int index)
        {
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

