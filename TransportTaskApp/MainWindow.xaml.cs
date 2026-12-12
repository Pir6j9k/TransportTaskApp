
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using ClosedXML.Excel;

namespace TransportTaskApp;

public partial class MainWindow : Window
{
    private int _m = 3;
    private int _n = 4;

    private TextBox[,] _costBoxes = null!;
    private TextBox[] _supplyBoxes = null!;
    private TextBox[] _demandBoxes = null!;

    private bool _created;
    private TransportResult? _lastResult;

    public MainWindow()
    {
        InitializeComponent();
        BuildTable();
    }

    // Создание таблицы с заданной размерностью
    private void BtnCreate_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(TbSuppliers.Text, out int m) ||
            !int.TryParse(TbConsumers.Text, out int n) ||
            m < 1 || m > 15 || n < 1 || n > 15)
        {
            MessageBox.Show(
                "Введите корректные размерности (1..15).",
                "Ошибка",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);

            return;
        }

        _m = m;
        _n = n;

        _lastResult = null;
        TbSummary.Text = "";
        TbLog.Text = "";
        ResultGridContainer.Children.Clear();

        BuildTable();
    }

    // Построение таблицы исходных данных
    private void BuildTable()
    {
        _created = false;

        DataGridContainer.Children.Clear();
        DataGridContainer.RowDefinitions.Clear();
        DataGridContainer.ColumnDefinitions.Clear();

        for (int i = 0; i < _m + 2; i++)
        {
            DataGridContainer.RowDefinitions.Add(
                new RowDefinition { Height = GridLength.Auto });
        }

        for (int j = 0; j < _n + 2; j++)
        {
            DataGridContainer.ColumnDefinitions.Add(
                new ColumnDefinition { Width = GridLength.Auto });
        }

        _costBoxes = new TextBox[_m, _n];
        _supplyBoxes = new TextBox[_m];
        _demandBoxes = new TextBox[_n];

        // Заголовки потребителей
        for (int j = 0; j < _n; j++)
        {
            AddGridText(
                DataGridContainer,
                $"B{j + 1}",
                0,
                j + 1,
                FontWeights.Bold);
        }

        AddGridText(
            DataGridContainer,
            "Запасы",
            0,
            _n + 1,
            FontWeights.Bold);

        // Строки поставщиков
        for (int i = 0; i < _m; i++)
        {
            AddGridText(
                DataGridContainer,
                $"A{i + 1}",
                i + 1,
                0,
                FontWeights.Bold);

            for (int j = 0; j < _n; j++)
            {
                var cell = MakeCell();

                Grid.SetRow(cell, i + 1);
                Grid.SetColumn(cell, j + 1);

                DataGridContainer.Children.Add(cell);
                _costBoxes[i, j] = cell;
            }

            var supply = MakeCell("0");

            Grid.SetRow(supply, i + 1);
            Grid.SetColumn(supply, _n + 1);

            DataGridContainer.Children.Add(supply);
            _supplyBoxes[i] = supply;
        }

        // Строка потребностей
        AddGridText(
            DataGridContainer,
            "Потребности",
            _m + 1,
            0,
            FontWeights.Bold);

        for (int j = 0; j < _n; j++)
        {
            var cell = MakeCell("0");

            Grid.SetRow(cell, _m + 1);
            Grid.SetColumn(cell, j + 1);

            DataGridContainer.Children.Add(cell);
            _demandBoxes[j] = cell;
        }

        _created = true;
    }

    private static void AddGridText(
        Grid grid,
        string text,
        int row,
        int column,
        FontWeight? weight = null)
    {
        var tb = new TextBlock
        {
            Text = text,
            Margin = new Thickness(6, 4, 6, 4),
            FontWeight = weight ?? FontWeights.Normal,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };

        Grid.SetRow(tb, row);
        Grid.SetColumn(tb, column);

        grid.Children.Add(tb);
    }

    private static TextBox MakeCell(string text = "")
    {
        return new TextBox
        {
            Text = text,
            Width = 90,
            Margin = new Thickness(2),
            TextAlignment = TextAlignment.Center,
            Padding = new Thickness(3)
        };
    }

    // Очистка данных
    private void BtnClear_Click(object sender, RoutedEventArgs e)
    {
        BuildTable();

        TbSummary.Text = "";
        TbLog.Text = "";

        ResultGridContainer.Children.Clear();
        ResultGridContainer.RowDefinitions.Clear();
        ResultGridContainer.ColumnDefinitions.Clear();

        _lastResult = null;
    }

    // Получение числовых данных из таблицы
    private (double[] supplies, double[] demands, double[,] costs)
        ReadInputData()
    {
        var costs = new double[_m, _n];
        var supplies = new double[_m];
        var demands = new double[_n];

        for (int i = 0; i < _m; i++)
        {
            if (!double.TryParse(_supplyBoxes[i].Text, out supplies[i]) ||
                !double.IsFinite(supplies[i]) || supplies[i] < 0)
            {
                throw new Exception(
                    $"Некорректное значение запасов A{i + 1}.");
            }

            for (int j = 0; j < _n; j++)
            {
                if (!double.TryParse(_costBoxes[i, j].Text, out costs[i, j]) ||
                    !double.IsFinite(costs[i, j]))
                {
                    throw new Exception(
                        $"Некорректный тариф ({i + 1},{j + 1}).");
                }
            }
        }

        for (int j = 0; j < _n; j++)
        {
            if (!double.TryParse(_demandBoxes[j].Text, out demands[j]) ||
                !double.IsFinite(demands[j]) || demands[j] < 0)
            {
                throw new Exception(
                    $"Некорректное значение потребностей B{j + 1}.");
            }
        }

        return (supplies, demands, costs);
    }

    // Расчёт транспортной задачи
    private void BtnSolve_Click(object sender, RoutedEventArgs e)
    {
        if (!_created)
            return;

        try
        {
            var (supplies, demands, costs) = ReadInputData();

            var sNames = Enumerable.Range(1, _m)
                .Select(i => $"A{i}").ToArray();

            var cNames = Enumerable.Range(1, _n)
                .Select(j => $"B{j}").ToArray();

            // Выбор одного из двух методов
            InitialPlanMethod method = CbMethod.SelectedIndex switch
            {
                0 => InitialPlanMethod.NorthWestCorner,
                1 => InitialPlanMethod.MinimumCost,
                _ => throw new Exception("Выберите метод решения.")
            };

            _lastResult = TransportSolver.Solve(
                supplies,
                demands,
                costs,
                sNames,
                cNames,
                balance: CbBalance.IsChecked == true,
                useOptimization: CbOptimize.IsChecked == true,
                method: method);

            ShowResult(_lastResult);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                ex.Message,
                "Ошибка",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    // Отображение результата
    private void ShowResult(TransportResult r)
    {
        TbLog.Text = string.Join(Environment.NewLine, r.Log);

        TbSummary.Text =
            $"Статус: {(r.Balanced ? "сбалансирована" : "несбалансирована")}" +
            Environment.NewLine +
            $"Итоговая стоимость: {r.TotalCost:F2}";

        ResultGridContainer.Children.Clear();
        ResultGridContainer.RowDefinitions.Clear();
        ResultGridContainer.ColumnDefinitions.Clear();

        int m = r.Plan.GetLength(0);
        int n = r.Plan.GetLength(1);

        for (int i = 0; i < m + 2; i++)
            ResultGridContainer.RowDefinitions.Add(
                new RowDefinition { Height = GridLength.Auto });

        for (int j = 0; j < n + 2; j++)
            ResultGridContainer.ColumnDefinitions.Add(
                new ColumnDefinition { Width = GridLength.Auto });

        for (int j = 0; j < n; j++)
            AddGridText(
                ResultGridContainer,
                r.ConsumerNames[j],
                0,
                j + 1,
                FontWeights.Bold);

        AddGridText(
            ResultGridContainer,
            "Запасы",
            0,
            n + 1,
            FontWeights.Bold);

        for (int i = 0; i < m; i++)
        {
            AddGridText(
                ResultGridContainer,
                r.SupplierNames[i],
                i + 1,
                0,
                FontWeights.Bold);

            for (int j = 0; j < n; j++)
            {
                double value = r.Plan[i, j];

                var cell = new Border
                {
                    BorderBrush = Brushes.Gray,
                    BorderThickness = new Thickness(1),
                    Margin = new Thickness(1),
                    Padding = new Thickness(6, 3, 6, 3),
                    Background = value > 1e-9
                        ? Brushes.SkyBlue
                        : Brushes.White,

                    Child = new TextBlock
                    {
                        Text = $"{(value > 1e-9 ? value.ToString("F2") : "—")}\n" +
                               $"({r.Costs[i, j]:F2})",
                        TextAlignment = TextAlignment.Center,
                        FontSize = 14
                    }
                };

                Grid.SetRow(cell, i + 1);
                Grid.SetColumn(cell, j + 1);

                ResultGridContainer.Children.Add(cell);
            }

            AddGridText(
                ResultGridContainer,
                r.Supplies[i].ToString("F2"),
                i + 1,
                n + 1);
        }

        AddGridText(
            ResultGridContainer,
            "Потребности",
            m + 1,
            0,
            FontWeights.Bold);

        for (int j = 0; j < n; j++)
        {
            AddGridText(
                ResultGridContainer,
                r.Demands[j].ToString("F2"),
                m + 1,
                j + 1);
        }
    }

    // Загрузка исходных данных из Excel
    private void BtnImportExcel_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "Excel файлы (*.xlsx)|*.xlsx",
            Title = "Загрузить транспортную задачу"
        };

        if (dialog.ShowDialog() != true)
            return;

        try
        {
            using var workbook = new XLWorkbook(dialog.FileName);

            var sheet = workbook.Worksheet("Исходные данные");
            var used = sheet.RangeUsed();

            if (used == null)
                throw new Exception("Excel-файл пуст.");

            int rows = used.RowCount();
            int cols = used.ColumnCount();

            int m = rows - 2;
            int n = cols - 2;

            if (m < 1 || m > 15 || n < 1 || n > 15)
                throw new Exception("Размерность таблицы должна быть от 1 до 15.");

            // Сначала считываем данные, затем изменяем интерфейс
            var costs = new double[m, n];
            var supplies = new double[m];
            var demands = new double[n];

            for (int i = 0; i < m; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    costs[i, j] = sheet.Cell(i + 2, j + 2).GetDouble();
                }

                supplies[i] = sheet.Cell(i + 2, n + 2).GetDouble();
            }

            for (int j = 0; j < n; j++)
                demands[j] = sheet.Cell(m + 2, j + 2).GetDouble();

            ValidateExcelData(costs, supplies, demands);

            _m = m;
            _n = n;

            TbSuppliers.Text = m.ToString();
            TbConsumers.Text = n.ToString();

            BuildTable();

            for (int i = 0; i < m; i++)
            {
                _supplyBoxes[i].Text = supplies[i].ToString();

                for (int j = 0; j < n; j++)
                    _costBoxes[i, j].Text = costs[i, j].ToString();
            }

            for (int j = 0; j < n; j++)
                _demandBoxes[j].Text = demands[j].ToString();

            _lastResult = null;
            TbSummary.Text = "";
            TbLog.Text = "";
            ResultGridContainer.Children.Clear();

            MessageBox.Show(
                "Данные успешно загружены из Excel.",
                "Загрузка",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Ошибка загрузки Excel: " + ex.Message,
                "Ошибка",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private static void ValidateExcelData(
        double[,] costs,
        double[] supplies,
        double[] demands)
    {
        foreach (double value in costs)
        {
            if (!double.IsFinite(value))
                throw new Exception("В тарифах обнаружено некорректное число.");
        }

        foreach (double value in supplies)
        {
            if (!double.IsFinite(value) || value < 0)
                throw new Exception("Некорректные запасы.");
        }

        foreach (double value in demands)
        {
            if (!double.IsFinite(value) || value < 0)
                throw new Exception("Некорректные потребности.");
        }
    }

    // Выгрузка исходных данных и результата в Excel
    private void BtnExportExcel_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var (supplies, demands, costs) = ReadInputData();

            var dialog = new SaveFileDialog
            {
                Filter = "Excel файлы (*.xlsx)|*.xlsx",
                DefaultExt = ".xlsx",
                FileName = "TransportTask.xlsx",
                Title = "Сохранить транспортную задачу"
            };

            if (dialog.ShowDialog() != true)
                return;

            using var workbook = new XLWorkbook();

            // Лист с исходными данными
            var inputSheet = workbook.Worksheets.Add("Исходные данные");

            inputSheet.Cell(1, 1).Value = "Поставщики / Потребители";

            for (int j = 0; j < _n; j++)
                inputSheet.Cell(1, j + 2).Value = $"B{j + 1}";

            inputSheet.Cell(1, _n + 2).Value = "Запасы";

            for (int i = 0; i < _m; i++)
            {
                inputSheet.Cell(i + 2, 1).Value = $"A{i + 1}";

                for (int j = 0; j < _n; j++)
                    inputSheet.Cell(i + 2, j + 2).Value = costs[i, j];

                inputSheet.Cell(i + 2, _n + 2).Value = supplies[i];
            }

            inputSheet.Cell(_m + 2, 1).Value = "Потребности";

            for (int j = 0; j < _n; j++)
                inputSheet.Cell(_m + 2, j + 2).Value = demands[j];

            FormatSheet(inputSheet);

            // Лист с результатом, если задача уже рассчитана
            if (_lastResult != null)
            {
                var resultSheet = workbook.Worksheets.Add("Результат");

                var r = _lastResult;
                int m = r.Plan.GetLength(0);
                int n = r.Plan.GetLength(1);

                resultSheet.Cell(1, 1).Value = "Поставщики / Потребители";

                for (int j = 0; j < n; j++)
                    resultSheet.Cell(1, j + 2).Value = r.ConsumerNames[j];

                resultSheet.Cell(1, n + 2).Value = "Запасы";

                for (int i = 0; i < m; i++)
                {
                    resultSheet.Cell(i + 2, 1).Value = r.SupplierNames[i];

                    for (int j = 0; j < n; j++)
                    {
                        resultSheet.Cell(i + 2, j + 2).Value =
                            r.Plan[i, j];
                    }

                    resultSheet.Cell(i + 2, n + 2).Value =
                        r.Supplies[i];
                }

                resultSheet.Cell(m + 2, 1).Value = "Потребности";

                for (int j = 0; j < n; j++)
                    resultSheet.Cell(m + 2, j + 2).Value = r.Demands[j];

                resultSheet.Cell(m + 4, 1).Value = "Итоговая стоимость";
                resultSheet.Cell(m + 4, 2).Value = r.TotalCost;

                resultSheet.Cell(m + 5, 1).Value = "Статус";
                resultSheet.Cell(m + 5, 2).Value =
                    r.Balanced ? "Сбалансирована" : "Несбалансирована";

                resultSheet.Cell(m + 7, 1).Value = "Журнал расчёта";

                for (int i = 0; i < r.Log.Count; i++)
                    resultSheet.Cell(m + 8 + i, 1).Value = r.Log[i];

                FormatSheet(resultSheet);
            }

            workbook.SaveAs(dialog.FileName);

            MessageBox.Show(
                "Данные успешно сохранены в Excel.",
                "Экспорт",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Ошибка выгрузки: " + ex.Message,
                "Ошибка",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    // Автоматическое форматирование листа
    private static void FormatSheet(IXLWorksheet sheet)
    {
        var range = sheet.RangeUsed();

        if (range == null)
            return;

        range.Style.Alignment.Horizontal =
            XLAlignmentHorizontalValues.Center;

        range.Style.Alignment.Vertical =
            XLAlignmentVerticalValues.Center;

        range.Style.Border.OutsideBorder =
            XLBorderStyleValues.Thin;

        range.Style.Border.InsideBorder =
            XLBorderStyleValues.Thin;

        sheet.Row(1).Style.Font.Bold = true;
        sheet.Columns().AdjustToContents();
    }
}
