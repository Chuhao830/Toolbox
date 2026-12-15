using System.Collections.Generic;

namespace Toolbox
{
    public class Material
    {
        public string Name;
        public double Density; // g/cm³
        public string Group;
        public Material(string n, double d, string g) { Name = n; Density = d; Group = g; }
    }

    public static class MaterialData
    {
        public static readonly List<Material> All = new List<Material>
        {
            // 钢铁
            new Material("碳素钢（Q235/45#）", 7.85, "钢铁"),
            new Material("合金钢（40Cr等）", 7.85, "钢铁"),
            new Material("不锈钢 304", 7.93, "钢铁"),
            new Material("不锈钢 316L", 7.98, "钢铁"),
            new Material("不锈钢 430", 7.70, "钢铁"),
            new Material("工具钢（Cr12等）", 7.85, "钢铁"),
            new Material("灰口铸铁 HT200", 7.20, "钢铁"),
            new Material("球墨铸铁 QT450", 7.30, "钢铁"),
            new Material("铸钢 ZG270-500", 7.80, "钢铁"),
            new Material("硬质合金 YG8", 14.50, "钢铁"),
            // 有色
            new Material("纯铜/紫铜 T2", 8.96, "有色"),
            new Material("黄铜 H62", 8.50, "有色"),
            new Material("黄铜 H68", 8.50, "有色"),
            new Material("青铜 QSn6.5-0.1", 8.80, "有色"),
            new Material("铝 纯铝 1060", 2.70, "有色"),
            new Material("铝合金 6061", 2.70, "有色"),
            new Material("铝合金 7075", 2.81, "有色"),
            new Material("铸铝 ZL104", 2.65, "有色"),
            new Material("锌合金 Zamak3", 6.60, "有色"),
            new Material("铅 Pb", 11.34, "有色"),
            new Material("锡 Sn", 7.30, "有色"),
            new Material("镍 Ni", 8.90, "有色"),
            new Material("钛 Ti", 4.51, "有色"),
            new Material("钛合金 TC4", 4.43, "有色"),
            new Material("镁合金 AZ91", 1.80, "有色"),
            new Material("钨 W", 19.30, "有色"),
            new Material("银 Ag", 10.49, "有色"),
            new Material("金 Au", 19.32, "有色"),
            // 非金属
            new Material("尼龙 PA66", 1.14, "塑料"),
            new Material("尼龙 PA6", 1.13, "塑料"),
            new Material("聚甲醛 POM", 1.41, "塑料"),
            new Material("ABS", 1.05, "塑料"),
            new Material("PVC（硬）", 1.40, "塑料"),
            new Material("PEEK", 1.32, "塑料"),
            new Material("聚四氟乙烯 PTFE", 2.20, "塑料"),
            new Material("有机玻璃 PMMA", 1.19, "塑料"),
            new Material("聚碳酸酯 PC", 1.20, "塑料"),
            new Material("环氧树脂", 1.20, "塑料"),
            new Material("电木/酚醛层压板", 1.30, "塑料"),
            new Material("橡胶（天然生胶）", 0.92, "非金属"),
            new Material("橡胶（含填料制品）", 1.15, "非金属"),
            new Material("玻璃", 2.50, "非金属"),
            new Material("氧化铝陶瓷 95瓷", 3.70, "非金属"),
            new Material("氧化铝陶瓷 99瓷", 3.85, "非金属"),
            new Material("木材 松木", 0.50, "非金属"),
            new Material("木材 橡木", 0.70, "非金属"),
            new Material("混凝土", 2.40, "非金属"),
            new Material("水", 1.00, "其他")
        };

        public static double DensityOf(string name)
        {
            foreach (var m in All) if (m.Name == name) return m.Density;
            return 7.85;
        }
    }
}
