using ClosedXML.Excel;
using MiniMart.Shared.Responses;
using ReportService.DTOs;

namespace ReportService.Services;

/// <summary>
/// Xuất 5 loại báo cáo ra định dạng Excel (.xlsx) bằng ClosedXML.
/// Đảm bảo an toàn chống formula injection và giới hạn tối đa 5.000 dòng mỗi sheet.
/// </summary>
public class ReportExcelExportService : IReportExcelExportService
{
    public const int MaxRowsPerSheet = 5000;
    private const int InventoryFetchPageSize = 100;

    private static readonly string[] ValidTypes =
    {
        "revenue", "best-selling", "inventory", "promotions", "customers"
    };

    private static readonly TimeZoneInfo VietnamTimeZone = ResolveVietnamTimeZone();

    private readonly IReportAnalyticsService _analyticsService;
    private readonly ILogger<ReportExcelExportService> _logger;

    public ReportExcelExportService(
        IReportAnalyticsService analyticsService,
        ILogger<ReportExcelExportService> logger)
    {
        _analyticsService = analyticsService;
        _logger = logger;
    }

    public async Task<ExcelExportResult> ExportAsync(
        string? type,
        ReportQueryDto query,
        string createdBy,
        CancellationToken ct = default)
    {
        var normalizedType = type?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalizedType) || !ValidTypes.Contains(normalizedType))
        {
            return Fail(400, "Loại báo cáo (type) không hợp lệ. Chỉ hỗ trợ: revenue, best-selling, inventory, promotions, customers.");
        }

        var author = string.IsNullOrWhiteSpace(createdBy) ? "Admin" : createdBy.Trim();
        var exportedAtUtc = DateTime.UtcNow;

        using var workbook = new XLWorkbook();
        DateTime? fromDate;
        DateTime? toDate;

        switch (normalizedType)
        {
            case "revenue":
            {
                var res = await _analyticsService.GetRevenueReportAsync(query, ct);
                if (res.StatusCode != 200 || res.Body.Data == null)
                    return Fail(res.StatusCode, res.Body.Message);

                var report = res.Body.Data;
                fromDate = report.FromDate;
                toDate = report.ToDate;
                BuildRevenueSheet(workbook, report, author, exportedAtUtc);
                break;
            }
            case "best-selling":
            {
                var res = await _analyticsService.GetBestSellingReportAsync(query, ct);
                if (res.StatusCode != 200 || res.Body.Data == null)
                    return Fail(res.StatusCode, res.Body.Message);

                var report = res.Body.Data;
                fromDate = report.FromDate;
                toDate = report.ToDate;
                BuildBestSellingSheets(workbook, report, author, exportedAtUtc);
                break;
            }
            case "inventory":
            {
                var (report, errorResult) = await FetchFullInventoryForExportAsync(query, ct);
                if (errorResult != null)
                    return errorResult;

                fromDate = report!.FromDate;
                toDate = report.ToDate;
                BuildInventorySheets(workbook, report, author, exportedAtUtc);
                break;
            }
            case "promotions":
            {
                var res = await _analyticsService.GetPromotionsReportAsync(query, ct);
                if (res.StatusCode != 200 || res.Body.Data == null)
                    return Fail(res.StatusCode, res.Body.Message);

                var report = res.Body.Data;
                fromDate = report.FromDate;
                toDate = report.ToDate;
                BuildPromotionsSheet(workbook, report, author, exportedAtUtc);
                break;
            }
            case "customers":
            {
                var res = await _analyticsService.GetCustomersReportAsync(query, ct);
                if (res.StatusCode != 200 || res.Body.Data == null)
                    return Fail(res.StatusCode, res.Body.Message);

                var report = res.Body.Data;
                fromDate = report.FromDate;
                toDate = report.ToDate;
                BuildCustomersSheets(workbook, report, author, exportedAtUtc);
                break;
            }
            default:
                return Fail(400, "Loại báo cáo không hợp lệ.");
        }

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        var bytes = stream.ToArray();

        var fromTag = (fromDate ?? exportedAtUtc.AddDays(-29)).ToString("yyyyMMdd");
        var toTag = (toDate ?? exportedAtUtc).ToString("yyyyMMdd");
        var fileName = $"bao-cao-{normalizedType}-{fromTag}-{toTag}.xlsx";

        _logger.LogInformation(
            "Xuất báo cáo Excel: User={User}, Type={Type}, From={From:yyyy-MM-dd}, To={To:yyyy-MM-dd}, ExportedAtUtc={ExportedAt:O}",
            author, normalizedType, fromDate, toDate, exportedAtUtc);

        return new ExcelExportResult(true, 200, bytes, fileName);
    }

    private async Task<(ReportResult<InventoryReportDto>? Report, ExcelExportResult? Error)> FetchFullInventoryForExportAsync(
        ReportQueryDto query,
        CancellationToken ct)
    {
        var allStocks = new List<StockItemReportDto>();
        var allTransactions = new List<StockTransactionReportDto>();
        var warnings = new List<string>();
        DateTime? fromDate = null;
        DateTime? toDate = null;

        int maxPages = MaxRowsPerSheet / InventoryFetchPageSize; // 50 trang * 100 = 5.000 dòng
        int stockTotal = 0;
        int txTotal = 0;

        // Lấy toàn bộ tồn kho (tối đa 5.000 dòng)
        for (int page = 1; page <= maxPages; page++)
        {
            var pageQuery = new ReportQueryDto
            {
                FromDate = query.FromDate,
                ToDate = query.ToDate,
                LowStockOnly = query.LowStockOnly,
                Search = query.Search,
                Page = page,
                PageSize = InventoryFetchPageSize,
                TransactionPage = 1,
                TransactionPageSize = 1
            };

            var res = await _analyticsService.GetInventoryReportAsync(pageQuery, ct);
            if (res.StatusCode != 200 || res.Body.Data == null)
            {
                return (null, Fail(res.StatusCode, res.Body.Message));
            }

            var data = res.Body.Data;
            fromDate ??= data.FromDate;
            toDate ??= data.ToDate;
            stockTotal = data.Data.StockTotalItems;

            allStocks.AddRange(data.Data.Stocks);
            if (allStocks.Count >= stockTotal || data.Data.Stocks.Count < InventoryFetchPageSize)
            {
                break;
            }
        }

        if (stockTotal > MaxRowsPerSheet)
        {
            allStocks = allStocks.Take(MaxRowsPerSheet).ToList();
            warnings.Add($"Danh sách tồn kho vượt quá {MaxRowsPerSheet:N0} dòng ({stockTotal:N0} dòng), file chỉ xuất {MaxRowsPerSheet:N0} dòng đầu tiên.");
        }

        // Lấy toàn bộ lịch sử nhập xuất (tối đa 5.000 dòng)
        for (int txPage = 1; txPage <= maxPages; txPage++)
        {
            var pageQuery = new ReportQueryDto
            {
                FromDate = query.FromDate,
                ToDate = query.ToDate,
                LowStockOnly = query.LowStockOnly,
                Search = query.Search,
                Page = 1,
                PageSize = 1,
                TransactionPage = txPage,
                TransactionPageSize = InventoryFetchPageSize
            };

            var res = await _analyticsService.GetInventoryReportAsync(pageQuery, ct);
            if (res.StatusCode != 200 || res.Body.Data == null)
            {
                return (null, Fail(res.StatusCode, res.Body.Message));
            }

            var data = res.Body.Data;
            txTotal = data.Data.TransactionTotalItems;

            allTransactions.AddRange(data.Data.Transactions);
            if (allTransactions.Count >= txTotal || data.Data.Transactions.Count < InventoryFetchPageSize)
            {
                break;
            }
        }

        if (txTotal > MaxRowsPerSheet)
        {
            allTransactions = allTransactions.Take(MaxRowsPerSheet).ToList();
            warnings.Add($"Lịch sử nhập xuất vượt quá {MaxRowsPerSheet:N0} dòng ({txTotal:N0} dòng), file chỉ xuất {MaxRowsPerSheet:N0} dòng đầu tiên.");
        }

        return (new ReportResult<InventoryReportDto>
        {
            FromDate = fromDate,
            ToDate = toDate,
            Warnings = warnings,
            IsPartial = warnings.Count > 0,
            Data = new InventoryReportDto
            {
                StockTotalItems = stockTotal,
                LowStockItemsCount = allStocks.Count(s => s.IsLowStock),
                Stocks = allStocks,
                TransactionTotalItems = txTotal,
                Transactions = allTransactions
            }
        }, null);
    }

    private static void BuildRevenueSheet(XLWorkbook wb, ReportResult<RevenueReportDto> report, string author, DateTime exportedAtUtc)
    {
        var ws = wb.Worksheets.Add("Doanh thu");
        int row = WriteReportHeader(ws, "BÁO CÁO DOANH THU", report.FromDate, report.ToDate, author, exportedAtUtc, report.Warnings);

        var headers = new[] { "Kỳ", "Số đơn hàng", "Doanh thu gộp (VNĐ)", "Giảm giá (VNĐ)", "Doanh thu thực (VNĐ)" };
        WriteTableHeader(ws, row, headers);
        int headerRow = row;
        row++;

        foreach (var item in report.Data.Items.Take(MaxRowsPerSheet))
        {
            SetSafeText(ws.Cell(row, 1), item.Period);
            ws.Cell(row, 2).Value = item.OrderCount;
            ws.Cell(row, 3).Value = item.GrossAmount;
            ws.Cell(row, 4).Value = item.DiscountAmount;
            ws.Cell(row, 5).Value = item.Revenue;

            ws.Cell(row, 2).Style.NumberFormat.Format = "#,##0";
            ws.Cell(row, 3).Style.NumberFormat.Format = "#,##0";
            ws.Cell(row, 4).Style.NumberFormat.Format = "#,##0";
            ws.Cell(row, 5).Style.NumberFormat.Format = "#,##0";
            row++;
        }

        // Dòng tổng cộng
        SetSafeText(ws.Cell(row, 1), "Tổng cộng");
        ws.Cell(row, 2).Value = report.Data.TotalOrderCount;
        ws.Cell(row, 3).Value = report.Data.TotalGrossAmount;
        ws.Cell(row, 4).Value = report.Data.TotalDiscountAmount;
        ws.Cell(row, 5).Value = report.Data.TotalRevenue;
        StyleTotalRow(ws, row, 5, new[] { 2, 3, 4, 5 });

        if (report.Data.EstimatedProfit.HasValue)
        {
            row += 2;
            SetSafeText(ws.Cell(row, 1), "Chi phí thất thoát hàng hủy (VNĐ)");
            ws.Cell(row, 1).Style.Font.Bold = true;
            ws.Cell(row, 2).Value = report.Data.DisposalLossAmount ?? 0m;
            ws.Cell(row, 2).Style.NumberFormat.Format = "#,##0";
            row++;
            SetSafeText(ws.Cell(row, 1), "Lợi nhuận ước tính (VNĐ)");
            ws.Cell(row, 1).Style.Font.Bold = true;
            ws.Cell(row, 2).Value = report.Data.EstimatedProfit.Value;
            ws.Cell(row, 2).Style.Font.Bold = true;
            ws.Cell(row, 2).Style.NumberFormat.Format = "#,##0";
        }

        FinalizeSheet(ws, headerRow);
    }

    private static void BuildBestSellingSheets(XLWorkbook wb, ReportResult<BestSellingReportDto> report, string author, DateTime exportedAtUtc)
    {
        var ws1 = wb.Worksheets.Add("Sản phẩm bán chạy");
        int row = WriteReportHeader(ws1, "BÁO CÁO SẢN PHẨM BÁN CHẠY", report.FromDate, report.ToDate, author, exportedAtUtc, report.Warnings);

        var headers = new[] { "Mã SP", "Tên sản phẩm", "Danh mục", "Số lượng bán", "Doanh thu (VNĐ)" };
        WriteTableHeader(ws1, row, headers);
        int headerRow1 = row;
        row++;

        foreach (var item in report.Data.Items.Take(MaxRowsPerSheet))
        {
            ws1.Cell(row, 1).Value = item.ProductId;
            SetSafeText(ws1.Cell(row, 2), item.ProductName);
            SetSafeText(ws1.Cell(row, 3), string.IsNullOrWhiteSpace(item.CategoryName) ? "Chưa phân loại" : item.CategoryName);
            ws1.Cell(row, 4).Value = item.QuantitySold;
            ws1.Cell(row, 5).Value = item.Revenue;

            ws1.Cell(row, 4).Style.NumberFormat.Format = "#,##0";
            ws1.Cell(row, 5).Style.NumberFormat.Format = "#,##0";
            row++;
        }

        SetSafeText(ws1.Cell(row, 1), "Tổng cộng");
        ws1.Cell(row, 4).Value = report.Data.Items.Sum(x => x.QuantitySold);
        ws1.Cell(row, 5).Value = report.Data.Items.Sum(x => x.Revenue);
        StyleTotalRow(ws1, row, 5, new[] { 4, 5 });
        FinalizeSheet(ws1, headerRow1);

        var ws2 = wb.Worksheets.Add("Tổng theo danh mục");
        int row2 = WriteReportHeader(ws2, "TỔNG HỢP BÁN CHẠY THEO DANH MỤC", report.FromDate, report.ToDate, author, exportedAtUtc, report.Warnings);
        WriteTableHeader(ws2, row2, new[] { "Danh mục", "Số lượng bán", "Doanh thu (VNĐ)" });
        int headerRow2 = row2;
        row2++;

        foreach (var cat in report.Data.CategorySummaries.Take(MaxRowsPerSheet))
        {
            SetSafeText(ws2.Cell(row2, 1), cat.CategoryName);
            ws2.Cell(row2, 2).Value = cat.QuantitySold;
            ws2.Cell(row2, 3).Value = cat.Revenue;
            ws2.Cell(row2, 2).Style.NumberFormat.Format = "#,##0";
            ws2.Cell(row2, 3).Style.NumberFormat.Format = "#,##0";
            row2++;
        }

        SetSafeText(ws2.Cell(row2, 1), "Tổng cộng");
        ws2.Cell(row2, 2).Value = report.Data.CategorySummaries.Sum(x => x.QuantitySold);
        ws2.Cell(row2, 3).Value = report.Data.CategorySummaries.Sum(x => x.Revenue);
        StyleTotalRow(ws2, row2, 3, new[] { 2, 3 });
        FinalizeSheet(ws2, headerRow2);
    }

    private static void BuildInventorySheets(XLWorkbook wb, ReportResult<InventoryReportDto> report, string author, DateTime exportedAtUtc)
    {
        var wsStock = wb.Worksheets.Add("Tồn kho");
        int row1 = WriteReportHeader(wsStock, "BÁO CÁO TỒN KHO HIỆN TẠI", report.FromDate, report.ToDate, author, exportedAtUtc, report.Warnings);
        WriteTableHeader(wsStock, row1, new[] { "Mã SP", "Barcode", "Tên sản phẩm", "Số lượng tồn", "Mức tối thiểu", "Sắp hết", "Cập nhật lúc" });
        int headerRow1 = row1;
        row1++;

        foreach (var s in report.Data.Stocks.Take(MaxRowsPerSheet))
        {
            wsStock.Cell(row1, 1).Value = s.ProductId;
            SetSafeText(wsStock.Cell(row1, 2), s.Barcode);
            SetSafeText(wsStock.Cell(row1, 3), s.ProductName);
            wsStock.Cell(row1, 4).Value = s.Quantity;
            wsStock.Cell(row1, 5).Value = s.MinStockLevel;
            SetSafeText(wsStock.Cell(row1, 6), s.IsLowStock ? "Có" : "Không");
            wsStock.Cell(row1, 7).Value = ToVietnamTime(s.LastUpdated);

            wsStock.Cell(row1, 4).Style.NumberFormat.Format = "#,##0";
            wsStock.Cell(row1, 5).Style.NumberFormat.Format = "#,##0";
            wsStock.Cell(row1, 7).Style.DateFormat.Format = "dd/MM/yyyy HH:mm";
            row1++;
        }

        SetSafeText(wsStock.Cell(row1, 1), "Tổng cộng");
        wsStock.Cell(row1, 4).Value = report.Data.Stocks.Sum(x => x.Quantity);
        StyleTotalRow(wsStock, row1, 7, new[] { 4 });
        FinalizeSheet(wsStock, headerRow1);

        var wsTx = wb.Worksheets.Add("Lịch sử nhập xuất");
        int row2 = WriteReportHeader(wsTx, "LỊCH SỬ NHẬP XUẤT KHO", report.FromDate, report.ToDate, author, exportedAtUtc, report.Warnings);
        WriteTableHeader(wsTx, row2, new[] { "Mã GD", "Mã SP", "Tên sản phẩm", "Loại GD", "Thay đổi", "Trước", "Sau", "Tham chiếu", "Người thực hiện", "Thời gian" });
        int headerRow2 = row2;
        row2++;

        foreach (var tx in report.Data.Transactions.Take(MaxRowsPerSheet))
        {
            wsTx.Cell(row2, 1).Value = tx.Id;
            wsTx.Cell(row2, 2).Value = tx.ProductId;
            SetSafeText(wsTx.Cell(row2, 3), tx.ProductName);
            SetSafeText(wsTx.Cell(row2, 4), tx.TransactionType);
            wsTx.Cell(row2, 5).Value = tx.QuantityChange;
            wsTx.Cell(row2, 6).Value = tx.QuantityBefore;
            wsTx.Cell(row2, 7).Value = tx.QuantityAfter;
            SetSafeText(wsTx.Cell(row2, 8), tx.ReferenceId);
            SetSafeText(wsTx.Cell(row2, 9), tx.CreatedBy);
            wsTx.Cell(row2, 10).Value = ToVietnamTime(tx.CreatedDate);

            wsTx.Cell(row2, 5).Style.NumberFormat.Format = "#,##0";
            wsTx.Cell(row2, 6).Style.NumberFormat.Format = "#,##0";
            wsTx.Cell(row2, 7).Style.NumberFormat.Format = "#,##0";
            wsTx.Cell(row2, 10).Style.DateFormat.Format = "dd/MM/yyyy HH:mm";
            row2++;
        }

        FinalizeSheet(wsTx, headerRow2);
    }

    private static void BuildPromotionsSheet(XLWorkbook wb, ReportResult<PromotionReportDto> report, string author, DateTime exportedAtUtc)
    {
        var ws = wb.Worksheets.Add("Khuyến mãi");
        int row = WriteReportHeader(ws, "BÁO CÁO HIỆU QUẢ KHUYẾN MÃI", report.FromDate, report.ToDate, author, exportedAtUtc, report.Warnings);
        WriteTableHeader(ws, row, new[] { "Mã CT", "Tên chương trình", "Lượt dùng", "Lượt hoàn", "Số đơn áp dụng", "Tổng tiền giảm (VNĐ)" });
        int headerRow = row;
        row++;

        foreach (var item in report.Data.Items.Take(MaxRowsPerSheet))
        {
            SetSafeText(ws.Cell(row, 1), item.Code);
            SetSafeText(ws.Cell(row, 2), item.Name);
            ws.Cell(row, 3).Value = item.UsageCount;
            ws.Cell(row, 4).Value = item.RefundedCount;
            ws.Cell(row, 5).Value = item.OrderCount;
            ws.Cell(row, 6).Value = item.TotalDiscount;

            ws.Cell(row, 3).Style.NumberFormat.Format = "#,##0";
            ws.Cell(row, 4).Style.NumberFormat.Format = "#,##0";
            ws.Cell(row, 5).Style.NumberFormat.Format = "#,##0";
            ws.Cell(row, 6).Style.NumberFormat.Format = "#,##0";
            row++;
        }

        SetSafeText(ws.Cell(row, 1), "Tổng cộng");
        ws.Cell(row, 3).Value = report.Data.TotalUsageCount;
        ws.Cell(row, 4).Value = report.Data.TotalRefundedCount;
        ws.Cell(row, 5).Value = report.Data.TotalOrderCount;
        ws.Cell(row, 6).Value = report.Data.TotalDiscountAmount;
        StyleTotalRow(ws, row, 6, new[] { 3, 4, 5, 6 });
        FinalizeSheet(ws, headerRow);
    }

    private static void BuildCustomersSheets(XLWorkbook wb, ReportResult<CustomerReportDto> report, string author, DateTime exportedAtUtc)
    {
        var wsTier = wb.Worksheets.Add("Phân nhóm theo hạng");
        int row1 = WriteReportHeader(wsTier, "BÁO CÁO KHÁCH HÀNG THEO HẠNG", report.FromDate, report.ToDate, author, exportedAtUtc, report.Warnings);
        WriteTableHeader(wsTier, row1, new[] { "Hạng thành viên", "Khách có mua", "Số đơn hàng", "Tổng chi tiêu (VNĐ)", "Đang hoạt động", "Đã khóa" });
        int headerRow1 = row1;
        row1++;

        foreach (var t in report.Data.TierBreakdown.Take(MaxRowsPerSheet))
        {
            SetSafeText(wsTier.Cell(row1, 1), t.Tier);
            wsTier.Cell(row1, 2).Value = t.BuyingCustomerCount;
            wsTier.Cell(row1, 3).Value = t.OrderCount;
            wsTier.Cell(row1, 4).Value = t.TotalPaid;
            wsTier.Cell(row1, 5).Value = t.TotalRegisteredActive;
            wsTier.Cell(row1, 6).Value = t.TotalRegisteredInactive;

            wsTier.Cell(row1, 2).Style.NumberFormat.Format = "#,##0";
            wsTier.Cell(row1, 3).Style.NumberFormat.Format = "#,##0";
            wsTier.Cell(row1, 4).Style.NumberFormat.Format = "#,##0";
            wsTier.Cell(row1, 5).Style.NumberFormat.Format = "#,##0";
            wsTier.Cell(row1, 6).Style.NumberFormat.Format = "#,##0";
            row1++;
        }

        SetSafeText(wsTier.Cell(row1, 1), "Tổng cộng");
        wsTier.Cell(row1, 2).Value = report.Data.ActiveBuyingCustomers;
        wsTier.Cell(row1, 3).Value = report.Data.TotalMemberOrders;
        wsTier.Cell(row1, 4).Value = report.Data.TotalPaid;
        StyleTotalRow(wsTier, row1, 6, new[] { 2, 3, 4 });
        FinalizeSheet(wsTier, headerRow1);

        var wsTop = wb.Worksheets.Add("Top khách hàng");
        int row2 = WriteReportHeader(wsTop, "TOP KHÁCH HÀNG CHI TIÊU CAO", report.FromDate, report.ToDate, author, exportedAtUtc, report.Warnings);
        WriteTableHeader(wsTop, row2, new[] { "Mã KH", "Họ tên", "Hạng", "Số đơn hàng", "Tổng chi tiêu (VNĐ)" });
        int headerRow2 = row2;
        row2++;

        foreach (var c in report.Data.TopCustomers.Take(MaxRowsPerSheet))
        {
            wsTop.Cell(row2, 1).Value = c.CustomerId;
            SetSafeText(wsTop.Cell(row2, 2), c.FullName);
            SetSafeText(wsTop.Cell(row2, 3), c.Tier);
            wsTop.Cell(row2, 4).Value = c.OrderCount;
            wsTop.Cell(row2, 5).Value = c.TotalPaid;

            wsTop.Cell(row2, 4).Style.NumberFormat.Format = "#,##0";
            wsTop.Cell(row2, 5).Style.NumberFormat.Format = "#,##0";
            row2++;
        }

        SetSafeText(wsTop.Cell(row2, 1), "Tổng cộng");
        wsTop.Cell(row2, 4).Value = report.Data.TopCustomers.Sum(x => x.OrderCount);
        wsTop.Cell(row2, 5).Value = report.Data.TopCustomers.Sum(x => x.TotalPaid);
        StyleTotalRow(wsTop, row2, 5, new[] { 4, 5 });
        FinalizeSheet(wsTop, headerRow2);
    }

    private static int WriteReportHeader(
        IXLWorksheet ws,
        string title,
        DateTime? fromDate,
        DateTime? toDate,
        string author,
        DateTime exportedAtUtc,
        List<string> warnings)
    {
        SetSafeText(ws.Cell(1, 1), title);
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 14;

        var fromStr = fromDate.HasValue ? ToVietnamTime(fromDate.Value).ToString("dd/MM/yyyy") : "-";
        var toStr = toDate.HasValue ? ToVietnamTime(toDate.Value).ToString("dd/MM/yyyy") : "-";
        SetSafeText(ws.Cell(2, 1), $"Khoảng thời gian: {fromStr} - {toStr}");
        SetSafeText(ws.Cell(3, 1), $"Người tạo: {author}");

        var vnTime = ToVietnamTime(exportedAtUtc);
        SetSafeText(ws.Cell(4, 1), $"Thời gian xuất: {exportedAtUtc:yyyy-MM-dd HH:mm:ss} UTC | {vnTime:dd/MM/yyyy HH:mm:ss} GMT+7");

        int nextRow = 5;
        if (warnings.Count > 0)
        {
            foreach (var warning in warnings)
            {
                SetSafeText(ws.Cell(nextRow, 1), $"Cảnh báo: {warning}");
                ws.Cell(nextRow, 1).Style.Font.Italic = true;
                ws.Cell(nextRow, 1).Style.Font.FontColor = XLColor.DarkOrange;
                nextRow++;
            }
        }

        return nextRow + 1;
    }

    private static void WriteTableHeader(IXLWorksheet ws, int row, string[] headers)
    {
        for (int col = 0; col < headers.Length; col++)
        {
            var cell = ws.Cell(row, col + 1);
            SetSafeText(cell, headers[col]);
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.LightGray;
        }
    }

    private static void StyleTotalRow(IXLWorksheet ws, int row, int totalCols, int[] numericCols)
    {
        for (int col = 1; col <= totalCols; col++)
        {
            ws.Cell(row, col).Style.Font.Bold = true;
            ws.Cell(row, col).Style.Border.TopBorder = XLBorderStyleValues.Thin;
        }

        foreach (var col in numericCols)
        {
            ws.Cell(row, col).Style.NumberFormat.Format = "#,##0";
        }
    }

    private static void FinalizeSheet(IXLWorksheet ws, int headerRow)
    {
        ws.SheetView.FreezeRows(headerRow);
        ws.Columns().AdjustToContents();
    }

    /// <summary>
    /// Chống formula injection: luôn ghi dưới dạng chuỗi và thêm tiền tố nháy đơn nếu bắt đầu bằng =, +, -, @.
    /// </summary>
    private static void SetSafeText(IXLCell cell, string? value)
    {
        var text = value ?? string.Empty;
        if (text.Length > 0 && (text[0] == '=' || text[0] == '+' || text[0] == '-' || text[0] == '@' || text[0] == '\t' || text[0] == '\r'))
        {
            text = "'" + text;
        }

        cell.Value = text;
        cell.Style.NumberFormat.Format = "@";
    }

    private static DateTime ToVietnamTime(DateTime utcTime)
    {
        var utc = utcTime.Kind == DateTimeKind.Utc
            ? utcTime
            : DateTime.SpecifyKind(utcTime, DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTimeFromUtc(utc, VietnamTimeZone);
    }

    private static TimeZoneInfo ResolveVietnamTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");
        }
        catch
        {
            return TimeZoneInfo.CreateCustomTimeZone("GMT+7", TimeSpan.FromHours(7), "GMT+7", "GMT+7");
        }
    }

    private static ExcelExportResult Fail(int statusCode, string message) =>
        new(false, statusCode, ErrorBody: ApiResponse<object>.Fail(message));
}
