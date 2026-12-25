// ============================================================
// 部品表（BOM）の循環チェックの動作確認サンプル
//
// 組立品Aが組立品Bを含み、BがAを含むような循環登録を、
// 追加の直前に再帰探索で検出して防ぐ。
// 探索済みの要素はHashSetに記録し、同じ組立品が複数の枝に
// 現れても二度たどらない。
// ============================================================

var failures = 0;

void Check(string title, bool condition)
{
    Console.WriteLine($"{(condition ? "OK " : "NG ")} {title}");
    if (!condition) failures++;
}

void CheckThrows(string title, Action action)
{
    try
    {
        action();
        Check(title, false);
    }
    catch (InvalidOperationException ex)
    {
        Console.WriteLine($"OK  {title}");
        Console.WriteLine($"    例外: {ex.Message}");
    }
}

// ---- 1. 通常のBOMと原価合計 ----
var motorUnit = new Assembly("モーターユニット");
motorUnit.Add(new Part("モーター", 3000m), 1);
motorUnit.Add(new Part("ギア", 500m), 2);

var productA = new Assembly("完成品A");
productA.Add(motorUnit, 2);
productA.Add(new Part("筐体", 1200m), 1);

// (3000 + 500×2) × 2 + 1200 = 9200
Check($"通常のBOMの原価合計が9200円になる（実際: {productA.TotalCost()}円）",
    productA.TotalCost() == 9200m);

// ---- 2. 同じ組立品の共有は循環ではない ----
var productB = new Assembly("完成品B");
productB.Add(motorUnit, 1);   // 完成品Aでも使っているモーターユニットを共有
productB.Add(motorUnit, 3);   // 同じ完成品の中でも複数箇所で使える

Check($"共有部品を含むBOMの原価合計が正しい（実際: {productB.TotalCost()}円）",
    productB.TotalCost() == 16000m);   // (3000 + 500×2) × (1 + 3)

// ---- 3. 自分自身の追加は循環 ----
var self = new Assembly("組立品X");
CheckThrows("自分自身を子として追加すると例外になる",
    () => self.Add(self, 1));

// ---- 4. 間接的な循環（A→B→C→A） ----
var a = new Assembly("組立品A");
var b = new Assembly("組立品B");
var c = new Assembly("組立品C");
a.Add(b, 1);
b.Add(c, 1);
c.Add(new Part("ねじ", 10m), 4);

CheckThrows("子孫を経由する循環（CにAを追加）で例外になる",
    () => c.Add(a, 1));
CheckThrows("子孫を経由する循環（CにBを追加）で例外になる",
    () => c.Add(b, 1));

// ---- 5. チェック失敗後も元のBOMは変わらない ----
Check($"循環チェック失敗後も原価合計が変わらない（実際: {a.TotalCost()}円）",
    a.TotalCost() == 40m);   // ねじ10円×4

Console.WriteLine();
if (failures == 0)
{
    Console.WriteLine("すべての確認が通りました。");
    return 0;
}

Console.WriteLine($"{failures}件の確認が失敗しました。");
return 1;

// ============================================================
// 部品表の要素
// ============================================================

public interface IBomItem
{
    string Name { get; }
    decimal TotalCost();
}

// 部品（葉）
public sealed class Part : IBomItem
{
    public string Name { get; }
    private readonly decimal _unitCost;

    public Part(string name, decimal unitCost)
    {
        Name = name;
        _unitCost = unitCost;
    }

    public decimal TotalCost() => _unitCost;
}

// 組立品（枝）
public sealed class Assembly : IBomItem
{
    public string Name { get; }
    private readonly List<(IBomItem Item, int Quantity)> _children = new();

    public Assembly(string name) => Name = name;

    public void Add(IBomItem item, int quantity)
    {
        // 追加しようとしている要素の中に自分がいたら循環になる。
        // visitedは1回のチェック専用（探す相手が変われば結論も変わる）。
        var visited = new HashSet<IBomItem>(ReferenceEqualityComparer.Instance);

        if (Contains(item, this, visited))
            throw new InvalidOperationException(
                $"循環する部品表は登録できません: {Name} に {item.Name} を追加できません");

        _children.Add((item, quantity));
    }

    // root の子孫（root 自身を含む）の中に target がいるかを探す。
    // 探索済みの要素はHashSetで記録し、二度たどらない。
    private static bool Contains(
        IBomItem root, IBomItem target, HashSet<IBomItem> visited)
    {
        if (ReferenceEquals(root, target))
            return true;

        // 探索済みなら、この先に target がいないことは確認済み。
        // Addの戻り値で「記録」と「探索済み判定」を同時に行う。
        if (!visited.Add(root))
            return false;

        if (root is Assembly assembly)
        {
            foreach (var (child, _) in assembly._children)
            {
                if (Contains(child, target, visited))
                    return true;
            }
        }

        return false;
    }

    public decimal TotalCost()
        => _children.Sum(c => c.Item.TotalCost() * c.Quantity);
}
