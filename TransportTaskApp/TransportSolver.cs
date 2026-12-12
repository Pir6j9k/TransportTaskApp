
using System;
using System.Collections.Generic;
using System.Linq;

namespace TransportTaskApp;

// Два доступных метода построения начального плана
public enum InitialPlanMethod
{
    NorthWestCorner,
    MinimumCost
}

public class TransportResult
{
    public double[,] Plan { get; set; } = null!;
    public double TotalCost { get; set; }
    public List<string> Log { get; } = new();
    public bool Balanced { get; set; }

    public double[] Supplies { get; set; } = null!;
    public double[] Demands { get; set; } = null!;
    public double[,] Costs { get; set; } = null!;

    public string[] SupplierNames { get; set; } = null!;
    public string[] ConsumerNames { get; set; } = null!;
}

public static class TransportSolver
{
    private const double Eps = 1e-9;

    // Балансировка транспортной задачи
    public static (
        double[] supplies,
        double[] demands,
        double[,] costs,
        string[] sNames,
        string[] cNames,
        bool addedSupplier,
        bool addedConsumer)
        Balance(
            double[] supplies,
            double[] demands,
            double[,] costs,
            string[] sNames,
            string[] cNames)
    {
        double sumS = supplies.Sum();
        double sumD = demands.Sum();

        if (Math.Abs(sumS - sumD) < Eps)
            return (supplies, demands, costs, sNames, cNames, false, false);

        if (sumS < sumD)
        {
            double diff = sumD - sumS;

            var newSup = supplies.Append(diff).ToArray();
            var newNames = sNames.Append("Фиктивный поставщик").ToArray();

            var newCosts = new double[costs.GetLength(0) + 1,
                                      costs.GetLength(1)];

            for (int i = 0; i < costs.GetLength(0); i++)
                for (int j = 0; j < costs.GetLength(1); j++)
                    newCosts[i, j] = costs[i, j];

            return (newSup, demands, newCosts, newNames,
                    cNames, true, false);
        }
        else
        {
            double diff = sumS - sumD;

            var newDem = demands.Append(diff).ToArray();
            var newNames = cNames.Append("Фиктивный потребитель").ToArray();

            var newCosts = new double[costs.GetLength(0),
                                      costs.GetLength(1) + 1];

            for (int i = 0; i < costs.GetLength(0); i++)
                for (int j = 0; j < costs.GetLength(1); j++)
                    newCosts[i, j] = costs[i, j];

            return (supplies, newDem, newCosts,
                    sNames, newNames, false, true);
        }
    }

    // Метод северо-западного угла
    private static (double[,] plan, bool[,] basis)
        NorthWestCorner(double[] supplies, double[] demands)
    {
        int m = supplies.Length;
        int n = demands.Length;

        var plan = new double[m, n];
        var basis = new bool[m, n];

        var s = (double[])supplies.Clone();
        var d = (double[])demands.Clone();

        int i = 0;
        int j = 0;

        while (i < m && j < n)
        {
            double x = Math.Min(s[i], d[j]);

            plan[i, j] = x;
            basis[i, j] = true;

            s[i] -= x;
            d[j] -= x;

            bool rowFinished = s[i] < Eps;
            bool colFinished = d[j] < Eps;

            if (rowFinished && colFinished)
            {
                i++;
                j++;
            }
            else if (rowFinished)
            {
                i++;
            }
            else
            {
                j++;
            }
        }

        CompleteBasis(basis);

        return (plan, basis);
    }

    // Метод минимального элемента
    private static (double[,] plan, bool[,] basis)
        MinimumCost(double[] supplies, double[] demands, double[,] costs)
    {
        int m = supplies.Length;
        int n = demands.Length;

        var plan = new double[m, n];
        var basis = new bool[m, n];

        var s = (double[])supplies.Clone();
        var d = (double[])demands.Clone();

        var activeRows = Enumerable.Repeat(true, m).ToArray();
        var activeCols = Enumerable.Repeat(true, n).ToArray();

        while (activeRows.Any(x => x) && activeCols.Any(x => x))
        {
            double minCost = double.MaxValue;
            int bi = -1;
            int bj = -1;

            // Поиск минимального тарифа среди активных клеток
            for (int i = 0; i < m; i++)
            {
                if (!activeRows[i])
                    continue;

                for (int j = 0; j < n; j++)
                {
                    if (!activeCols[j])
                        continue;

                    if (costs[i, j] < minCost)
                    {
                        minCost = costs[i, j];
                        bi = i;
                        bj = j;
                    }
                }
            }

            if (bi == -1)
                break;

            // Распределение максимально возможного объёма
            double x = Math.Min(s[bi], d[bj]);

            plan[bi, bj] = x;
            basis[bi, bj] = true;

            s[bi] -= x;
            d[bj] -= x;

            bool rowFinished = s[bi] < Eps;
            bool colFinished = d[bj] < Eps;

            if (rowFinished)
                activeRows[bi] = false;

            if (colFinished)
                activeCols[bj] = false;
        }

        // Дополняем базис нулевыми клетками
        CompleteBasis(basis);

        return (plan, basis);
    }

    // Дополнение базиса до связного остовного дерева.
    // Это необходимо для корректного вычисления потенциалов.
    private static void CompleteBasis(bool[,] basis)
    {
        int m = basis.GetLength(0);
        int n = basis.GetLength(1);

        int[] parent = Enumerable.Range(0, m + n).ToArray();

        int Find(int x)
        {
            if (parent[x] != x)
                parent[x] = Find(parent[x]);

            return parent[x];
        }

        bool Union(int a, int b)
        {
            a = Find(a);
            b = Find(b);

            if (a == b)
                return false;

            parent[a] = b;
            return true;
        }

        // Сначала учитываем уже существующие базисные клетки
        for (int i = 0; i < m; i++)
        {
            for (int j = 0; j < n; j++)
            {
                if (basis[i, j])
                    Union(i, m + j);
            }
        }

        // Затем добавляем нулевые базисные клетки,
        // пока все строки и столбцы не станут связными
        for (int i = 0; i < m; i++)
        {
            for (int j = 0; j < n; j++)
            {
                if (!basis[i, j] && Union(i, m + j))
                    basis[i, j] = true;
            }
        }
    }

    // Оптимизация методом потенциалов
    private static double[,] Optimize(
        double[,] costs,
        double[] supplies,
        double[] demands,
        double[,] plan,
        bool[,] basis,
        List<string> log)
    {
        int m = supplies.Length;
        int n = demands.Length;

        for (int iter = 0; iter < 1000; iter++)
        {
            var u = new double?[m];
            var v = new double?[n];

            u[0] = 0;

            bool changed = true;

            while (changed)
            {
                changed = false;

                for (int i = 0; i < m; i++)
                {
                    for (int j = 0; j < n; j++)
                    {
                        if (!basis[i, j])
                            continue;

                        if (u[i].HasValue && !v[j].HasValue)
                        {
                            v[j] = costs[i, j] - u[i]!.Value;
                            changed = true;
                        }
                        else if (!u[i].HasValue && v[j].HasValue)
                        {
                            u[i] = costs[i, j] - v[j]!.Value;
                            changed = true;
                        }
                    }
                }
            }

            // Проверяем, что потенциалы найдены для всех строк и столбцов
            if (u.Any(x => !x.HasValue) || v.Any(x => !x.HasValue))
                throw new InvalidOperationException(
                    "Не удалось построить связный базис для метода потенциалов.");

            double bestDelta = -Eps;
            int bi = -1;
            int bj = -1;

            // Поиск наиболее отрицательной оценки
            for (int i = 0; i < m; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    if (basis[i, j])
                        continue;

                    double delta =
                        costs[i, j] - u[i]!.Value - v[j]!.Value;

                    if (delta < bestDelta)
                    {
                        bestDelta = delta;
                        bi = i;
                        bj = j;
                    }
                }
            }

            if (bi == -1)
            {
                log.Add("Оптимальный план найден.");
                break;
            }

            var cycle = FindCycle(basis, bi, bj);

            if (cycle == null)
            {
                throw new InvalidOperationException(
                    "Не удалось построить цикл перераспределения.");
            }

            double theta = double.MaxValue;
            int leave = -1;

            for (int k = 1; k < cycle.Count; k += 2)
            {
                var (i, j) = cycle[k];

                if (plan[i, j] < theta)
                {
                    theta = plan[i, j];
                    leave = k;
                }
            }

            if (leave == -1)
                throw new InvalidOperationException("Ошибка выбора выходящей клетки.");

            // Перераспределение перевозок по циклу
            for (int k = 0; k < cycle.Count; k++)
            {
                var (i, j) = cycle[k];

                plan[i, j] += k % 2 == 0 ? theta : -theta;

                if (Math.Abs(plan[i, j]) < Eps)
                    plan[i, j] = 0;
            }

            basis[bi, bj] = true;

            var leavingCell = cycle[leave];

            basis[leavingCell.i, leavingCell.j] = false;
            plan[leavingCell.i, leavingCell.j] = 0;

            log.Add(
                $"Итерация {iter + 1}: клетка ({bi + 1},{bj + 1}), " +
                $"θ={theta:F2}, Δ={bestDelta:F2}");
        }

        return plan;
    }

    // Поиск цикла перераспределения
    private static List<(int i, int j)>? FindCycle(
        bool[,] basis,
        int startI,
        int startJ)
    {
        int m = basis.GetLength(0);
        int n = basis.GetLength(1);

        var path = new List<(int i, int j)>
        {
            (startI, startJ)
        };

        bool Dfs(int ci, int cj, bool horizontal)
        {
            if (horizontal)
            {
                for (int j = 0; j < n; j++)
                {
                    if (j == cj || !basis[ci, j])
                        continue;

                    if (path.Contains((ci, j)))
                        continue;

                    path.Add((ci, j));

                    if (Dfs(ci, j, false))
                        return true;

                    path.RemoveAt(path.Count - 1);
                }
            }
            else
            {
                for (int i = 0; i < m; i++)
                {
                    if (i == ci)
                        continue;

                    if (i == startI && cj == startJ && path.Count >= 4)
                        return true;

                    if (!basis[i, cj])
                        continue;

                    if (path.Contains((i, cj)))
                        continue;

                    path.Add((i, cj));

                    if (Dfs(i, cj, true))
                        return true;

                    path.RemoveAt(path.Count - 1);
                }
            }

            return false;
        }

        return Dfs(startI, startJ, true) ? path : null;
    }

    // Главный метод решения
    public static TransportResult Solve(
        double[] supplies,
        double[] demands,
        double[,] costs,
        string[] sNames,
        string[] cNames,
        bool balance,
        bool useOptimization,
        InitialPlanMethod method)
    {
        var result = new TransportResult();

        double sumS = supplies.Sum();
        double sumD = demands.Sum();

        result.Balanced = Math.Abs(sumS - sumD) < Eps;

        if (!result.Balanced && !balance)
        {
            throw new InvalidOperationException(
                $"Задача несбалансирована: запасы = {sumS}, " +
                $"потребности = {sumD}.");
        }

        if (!result.Balanced)
        {
            var balanced = Balance(
                supplies, demands, costs, sNames, cNames);

            supplies = balanced.supplies;
            demands = balanced.demands;
            costs = balanced.costs;
            sNames = balanced.sNames;
            cNames = balanced.cNames;

            result.Log.Add(
                balanced.addedSupplier
                    ? "Добавлен фиктивный поставщик."
                    : "Добавлен фиктивный потребитель.");

            result.Balanced = true;
        }

        result.Log.Add(
            method == InitialPlanMethod.NorthWestCorner
                ? "Начальный план: метод северо-западного угла."
                : "Начальный план: метод минимального элемента.");

        result.Supplies = supplies;
        result.Demands = demands;
        result.Costs = costs;
        result.SupplierNames = sNames;
        result.ConsumerNames = cNames;

        // Построение начального плана выбранным методом
        var initial = method switch
        {
            InitialPlanMethod.NorthWestCorner =>
                NorthWestCorner(supplies, demands),

            InitialPlanMethod.MinimumCost =>
                MinimumCost(supplies, demands, costs),

            _ => throw new ArgumentOutOfRangeException(nameof(method))
        };

        double[,] plan = initial.plan;
        bool[,] basis = initial.basis;

        // При необходимости запускаем оптимизацию
        if (useOptimization)
        {
            plan = Optimize(
                costs,
                supplies,
                demands,
                plan,
                basis,
                result.Log);
        }
        else
        {
            result.Log.Add("Оптимизация отключена.");
        }

        result.Plan = plan;

        // Подсчёт итоговой стоимости
        double total = 0;

        for (int i = 0; i < plan.GetLength(0); i++)
        {
            for (int j = 0; j < plan.GetLength(1); j++)
            {
                total += plan[i, j] * costs[i, j];
            }
        }

        result.TotalCost = total;

        result.Log.Add($"Итоговая стоимость: {total:F2}");

        return result;
    }
}
