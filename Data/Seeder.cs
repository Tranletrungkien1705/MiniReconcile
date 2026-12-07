using Microsoft.EntityFrameworkCore;
using MiniReconcile.Models;
namespace MiniReconcile.Data;

public static class Seeder
{
    public static async Task SeedAsync(AppDbContext db)
    {
        await db.Database.EnsureCreatedAsync();
        await MigratePostgresAsync(db);
        if (!await db.Orgs.AnyAsync(o => o.Id == TenantContext.DefaultOrgId))
        { db.Orgs.Add(new Org { Id = TenantContext.DefaultOrgId, Name = "Doanh nghiệp Chuẩn — Đối soát", ApiKey = TenantContext.DefaultApiKey }); await db.SaveChangesAsync(); }

        if (!await db.Partners.AnyAsync())
        {
            var t = DateTime.Today;
            var p1 = new Partner { Code = "DL001", Name = "Đại lý Đông Đô", Phone = "0911000001", OpeningBalance = 50_000_000 };
            var p2 = new Partner { Code = "DL002", Name = "Đại lý Miền Nam", Phone = "0911000002", OpeningBalance = 0 };
            var p3 = new Partner { Code = "DL003", Name = "Đại lý Tây Bắc", Phone = "0911000003", OpeningBalance = 0 };
            db.Partners.AddRange(p1, p2, p3);
            await db.SaveChangesAsync();

            var l4 = new LedgerEntry { PartnerId = p2.Id, EntryDate = t.AddDays(-60), DocNo = "HD-2001", Type = LedgerType.Debit, Amount = 45_000_000, DueDate = t.AddDays(-30), Note = "Nhập xe" };
            var l5 = new LedgerEntry { PartnerId = p2.Id, EntryDate = t.AddDays(-25), DocNo = "PT-6001", Type = LedgerType.Credit, Amount = 45_000_000, Note = "Tất toán" };
            db.Ledger.AddRange(
                // Đông Đô: nợ cũ + hóa đơn quá hạn + thanh toán một phần
                new LedgerEntry { PartnerId = p1.Id, EntryDate = t.AddDays(-120), DocNo = "HD-1001", Type = LedgerType.Debit, Amount = 80_000_000, DueDate = t.AddDays(-90), Note = "Nhập lô xe Q1" },
                new LedgerEntry { PartnerId = p1.Id, EntryDate = t.AddDays(-40), DocNo = "PT-5001", Type = LedgerType.Credit, Amount = 60_000_000, Note = "Chuyển khoản" },
                new LedgerEntry { PartnerId = p1.Id, EntryDate = t.AddDays(-20), DocNo = "HD-1042", Type = LedgerType.Debit, Amount = 30_000_000, DueDate = t.AddDays(10), Note = "Phụ tùng" },
                // Miền Nam: mua và trả đủ
                l4, l5,
                // Tây Bắc: hóa đơn còn trong hạn
                new LedgerEntry { PartnerId = p3.Id, EntryDate = t.AddDays(-10), DocNo = "HD-3001", Type = LedgerType.Debit, Amount = 20_000_000, DueDate = t.AddDays(20), Note = "Nhập phụ tùng" });
            await db.SaveChangesAsync();

            if (!await db.Statements.AnyAsync())
            {
                var st = new Statement
                {
                    No = $"DS{t:yyyyMM}-DL002-001", PartnerId = p2.Id,
                    FromDate = t.AddDays(-65), ToDate = t.AddDays(-20),
                    OpeningBalance = 0, TotalDebit = 45_000_000, TotalCredit = 45_000_000, ClosingBalance = 0,
                    Status = StatementStatus.Confirmed, ConfirmedAt = DateTime.UtcNow.AddDays(-18)
                };
                db.Statements.Add(st);
                await db.SaveChangesAsync();
                l4.StatementId = st.Id; l5.StatementId = st.Id;
                await db.SaveChangesAsync();
            }
        }

        await SeedRichEnterpriseDataAsync(db);
    }

    /// <summary>Backfill idempotent 10 đối tác TMĐT/Logistics/Đại lý, 28 bút toán công nợ đa tuổi nợ và 7 bảng đối soát đa trạng thái.</summary>
    public static async Task SeedRichEnterpriseDataAsync(AppDbContext db)
    {
        var orgId = TenantContext.DefaultOrgId;
        var t = DateTime.Today;

        // 1. Backfill 10 Partners theo Code
        var partnerSpecs = new (string Code, string Name, string Phone, string Email, decimal Opening)[]
        {
            ("DT-TIKTOK", "TikTok Shop VN — Đối soát Ví Sàn", "02838221001", "settlement@tiktokshop.vn", 25_000_000),
            ("DT-SHOPEE", "Shopee VN — Đối soát Ví Sàn", "19001221", "finance-vn@shopee.com", 18_500_000),
            ("DT-VIETLOG", "VietLog Chính ngạch & Thông quan", "0903456789", "ketoan@vietlog.vn", 0),
            ("DL-HYD-GP", "Đại lý Hyundai Giải Phóng", "02436813968", "congno@hyundaigiaiphong.vn", 120_000_000),
            ("VC-GHTK", "Giao Hàng Tiết Kiệm (GHTK COD)", "19006092", "cod-reconcile@ghtk.co", 12_000_000),
            ("VC-GHN", "Giao Hàng Nhanh (GHN Express)", "1900636677", "doisoat@ghn.vn", 0),
            ("BH-PVI", "Tổng Công ty Bảo hiểm PVI", "02437335588", "boihoan@pvi.com.vn", 35_000_000),
            ("NPP-BACNAM", "Nhà phân phối Linh kiện Bắc Nam", "0912889900", "ar@linhkienbacnam.vn", 42_000_000),
            ("DL-HYD-PVD", "Đại lý Hyundai Phạm Văn Đồng", "02432123456", "kt@hyundaipvd.vn", 0),
            ("DN-B2B-TC", "Khối Quà tặng B2B TechCorp VN", "02839901122", "procurement@techcorp.vn", 15_000_000)
        };

        var partnerMap = (await db.Partners.IgnoreQueryFilters().Where(p => p.OrgId == orgId).ToListAsync())
            .GroupBy(p => p.Code, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var partnerAdded = false;
        foreach (var (code, name, phone, email, opening) in partnerSpecs)
        {
            if (!partnerMap.ContainsKey(code))
            {
                var p = new Partner { OrgId = orgId, Code = code, Name = name, Phone = phone, Email = email, OpeningBalance = opening };
                db.Partners.Add(p);
                partnerMap[code] = p;
                partnerAdded = true;
            }
        }
        if (partnerAdded) await db.SaveChangesAsync();

        // 2. Backfill 28 LedgerEntries (current, overdue 1-30 / 31-60 / 61-90 / >90, settled)
        var existingLedger = (await db.Ledger.IgnoreQueryFilters().Where(e => e.OrgId == orgId)
            .Select(e => new { e.PartnerId, e.DocNo }).ToListAsync())
            .Select(e => $"{e.PartnerId}|{e.DocNo.ToUpperInvariant()}")
            .ToHashSet();

        LedgerEntry MakeLedger(string partnerCode, int daysAgo, string docNo, LedgerType type, decimal amount, int? dueDaysOffset, string note)
            => new()
            {
                OrgId = orgId,
                PartnerId = partnerMap[partnerCode].Id,
                EntryDate = t.AddDays(-daysAgo),
                DocNo = docNo,
                Type = type,
                Amount = amount,
                DueDate = dueDaysOffset.HasValue ? t.AddDays(dueDaysOffset.Value) : null,
                Note = note
            };

        var richEntries = new List<LedgerEntry>
        {
            // TikTok Shop VN (DT-TIKTOK): đối soát tuần — đã xác nhận
            MakeLedger("DT-TIKTOK", 35, "TT-INV-2601", LedgerType.Debit, 154_000_000, -15, "Doanh thu đơn hàng TikTok Shop kỳ T11"),
            MakeLedger("DT-TIKTOK", 28, "TT-PAY-2601", LedgerType.Credit, 145_000_000, null, "Giải ngân ví TikTok Shop đợt 1"),
            MakeLedger("DT-TIKTOK", 10, "TT-INV-2602", LedgerType.Debit, 92_500_000, 10, "Doanh thu đơn hàng Mega Live 12/12"),
            MakeLedger("DT-TIKTOK", 4, "TT-PAY-2602", LedgerType.Credit, 50_000_000, null, "Giải ngân ví TikTok Shop đợt 2"),

            // Shopee VN (DT-SHOPEE): đang tranh chấp phí hoàn PiShip
            MakeLedger("DT-SHOPEE", 45, "SP-INV-2601", LedgerType.Debit, 110_000_000, -25, "Doanh thu Shopee Mall đợt 1"),
            MakeLedger("DT-SHOPEE", 32, "SP-PAY-2601", LedgerType.Credit, 98_500_000, null, "Giải ngân ví Shopee đợt 1"),
            MakeLedger("DT-SHOPEE", 14, "SP-INV-2602", LedgerType.Debit, 68_000_000, 6, "Doanh thu Shopee Mall đợt 2"),

            // VietLog Chính ngạch (DT-VIETLOG): tất toán sạch
            MakeLedger("DT-VIETLOG", 50, "VL-HD-091", LedgerType.Debit, 48_000_000, -20, "Cước vận chuyển tiểu ngạch -> chính ngạch lô Đèn"),
            MakeLedger("DT-VIETLOG", 38, "VL-UNC-091", LedgerType.Credit, 48_000_000, null, "Thanh toán đủ cước & phí hải quan"),
            MakeLedger("DT-VIETLOG", 12, "VL-HD-108", LedgerType.Debit, 34_500_000, 18, "Cước cont Cát Lái lô Hub USB-C"),

            // Đại lý Hyundai Giải Phóng (DL-HYD-GP): nợ quá hạn 60-90 & >90 ngày + thanh toán 1 phần
            MakeLedger("DL-HYD-GP", 130, "GP-HD-001", LedgerType.Debit, 280_000_000, -95, "Xuất lô phụ tùng & xe Creta Q3"),
            MakeLedger("DL-HYD-GP", 85, "GP-PT-001", LedgerType.Credit, 200_000_000, null, "Thanh toán công nợ đợt 1"),
            MakeLedger("DL-HYD-GP", 65, "GP-HD-018", LedgerType.Debit, 95_000_000, -35, "Lô phụ tùng bảo dưỡng RO tháng 10"),
            MakeLedger("DL-HYD-GP", 18, "GP-HD-029", LedgerType.Debit, 62_000_000, 12, "Xuất ắc quy AGM & má phanh gốm"),

            // GHTK COD (VC-GHTK): đã gửi đối soát chờ xác nhận
            MakeLedger("VC-GHTK", 40, "GHTK-COD-11", LedgerType.Debit, 76_400_000, -10, "Tiền thu hộ COD 420 đơn giao thành công"),
            MakeLedger("VC-GHTK", 22, "GHTK-CK-11", LedgerType.Credit, 70_000_000, null, "Đối soát chuyển khoản COD GHTK kỳ 1"),
            MakeLedger("VC-GHTK", 7, "GHTK-COD-12", LedgerType.Debit, 54_200_000, 8, "Tiền thu hộ COD tuần 1/12"),

            // Giao Hàng Nhanh (VC-GHN): trong hạn
            MakeLedger("VC-GHN", 20, "GHN-COD-08", LedgerType.Debit, 39_800_000, 5, "Tiền thu hộ COD miền Bắc"),
            MakeLedger("VC-GHN", 10, "GHN-CK-08", LedgerType.Credit, 39_800_000, null, "Tất toán COD GHN đúng hạn"),
            MakeLedger("VC-GHN", 5, "GHN-COD-12", LedgerType.Debit, 28_600_000, 15, "Tiền thu hộ COD đợt 12"),

            // Bảo hiểm PVI (BH-PVI): bồi thường bảo hiểm thân vỏ xe xưởng dịch vụ
            MakeLedger("BH-PVI", 75, "PVI-HS-401", LedgerType.Debit, 64_000_000, -45, "Hồ sơ bồi thường đồng sơn SantaFe"),
            MakeLedger("BH-PVI", 40, "PVI-TT-401", LedgerType.Credit, 50_000_000, null, "PVI giải ngân bồi thường đợt 1"),
            MakeLedger("BH-PVI", 15, "PVI-HS-419", LedgerType.Debit, 29_500_000, 15, "Hồ sơ bảo hiểm thân vỏ Creta"),

            // NPP Linh kiện Bắc Nam (NPP-BACNAM): quá hạn 31-60 ngày
            MakeLedger("NPP-BACNAM", 95, "BN-HD-112", LedgerType.Debit, 88_000_000, -65, "Đơn sỉ B2B Đèn màn hình & Hub MOQ 200"),
            MakeLedger("NPP-BACNAM", 55, "BN-PT-112", LedgerType.Credit, 65_000_000, null, "Chuyển khoản công nợ Bắc Nam"),
            MakeLedger("NPP-BACNAM", 25, "BN-HD-130", LedgerType.Debit, 54_000_000, -5, "Đơn sỉ Giá đỡ màn hình Dual Arm"),

            // Đại lý Hyundai Phạm Văn Đồng (DL-HYD-PVD) & TechCorp B2B (DN-B2B-TC)
            MakeLedger("DL-HYD-PVD", 30, "PVD-HD-05", LedgerType.Debit, 115_000_000, 0, "Phụ tùng bảo dưỡng định kỳ 40.000km"),
            MakeLedger("DN-B2B-TC", 16, "TC-B2B-09", LedgerType.Debit, 185_000_000, 14, "Đơn hàng 500 Bộ Quà tặng Doanh nghiệp Tech Kit")
        };

        var insertedEntries = new List<LedgerEntry>();
        foreach (var le in richEntries)
        {
            var key = $"{le.PartnerId}|{le.DocNo.ToUpperInvariant()}";
            if (!existingLedger.Contains(key))
            {
                db.Ledger.Add(le);
                existingLedger.Add(key);
                insertedEntries.Add(le);
            }
        }
        if (insertedEntries.Count > 0) await db.SaveChangesAsync();

        // 3. Backfill 7 Statements (Draft, Sent, Confirmed, Disputed, Closed) gắn đúng LedgerEntry
        var allEntries = await db.Ledger.IgnoreQueryFilters().Where(e => e.OrgId == orgId).ToListAsync();
        var existingStatements = (await db.Statements.IgnoreQueryFilters().Where(s => s.OrgId == orgId).Select(s => s.No).ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        async Task EnsureStatementAsync(string no, string partnerCode, DateTime from, DateTime to, StatementStatus status, DateTime? confirmedAt, string? disputeNote, params string[] docNos)
        {
            if (existingStatements.Contains(no)) return;
            var partner = partnerMap[partnerCode];
            var lines = allEntries.Where(e => e.PartnerId == partner.Id && docNos.Contains(e.DocNo, StringComparer.OrdinalIgnoreCase) && e.StatementId == null).ToList();
            if (lines.Count == 0) return;

            var prior = allEntries.Where(e => e.PartnerId == partner.Id && e.EntryDate < from && !docNos.Contains(e.DocNo, StringComparer.OrdinalIgnoreCase)).ToList();
            var opening = partner.OpeningBalance + prior.Sum(e => e.Signed);
            var debit = lines.Where(l => l.Type == LedgerType.Debit).Sum(l => l.Amount);
            var credit = lines.Where(l => l.Type == LedgerType.Credit).Sum(l => l.Amount);

            var st = new Statement
            {
                OrgId = orgId,
                No = no,
                PartnerId = partner.Id,
                FromDate = from,
                ToDate = to,
                OpeningBalance = opening,
                TotalDebit = debit,
                TotalCredit = credit,
                ClosingBalance = opening + debit - credit,
                Status = status,
                ConfirmedAt = confirmedAt,
                DisputeNote = disputeNote
            };
            db.Statements.Add(st);
            await db.SaveChangesAsync();

            foreach (var l in lines) l.StatementId = st.Id;
            await db.SaveChangesAsync();
            existingStatements.Add(no);
        }

        await EnsureStatementAsync("DS-2026-TT01", "DT-TIKTOK", t.AddDays(-40), t.AddDays(-20), StatementStatus.Confirmed, DateTime.UtcNow.AddDays(-18), null, "TT-INV-2601", "TT-PAY-2601");
        await EnsureStatementAsync("DS-2026-SP01", "DT-SHOPEE", t.AddDays(-50), t.AddDays(-20), StatementStatus.Disputed, null, "Chênh lệch 2.500.000đ phí hoàn đơn PiShip kỳ 11/2026", "SP-INV-2601", "SP-PAY-2601");
        await EnsureStatementAsync("DS-2026-VL01", "DT-VIETLOG", t.AddDays(-55), t.AddDays(-30), StatementStatus.Closed, DateTime.UtcNow.AddDays(-28), null, "VL-HD-091", "VL-UNC-091");
        await EnsureStatementAsync("DS-2026-GP01", "DL-HYD-GP", t.AddDays(-135), t.AddDays(-60), StatementStatus.Sent, null, null, "GP-HD-001", "GP-PT-001", "GP-HD-018");
        await EnsureStatementAsync("DS-2026-GHTK01", "VC-GHTK", t.AddDays(-45), t.AddDays(-15), StatementStatus.Sent, null, null, "GHTK-COD-11", "GHTK-CK-11");
        await EnsureStatementAsync("DS-2026-PVI01", "BH-PVI", t.AddDays(-80), t.AddDays(-30), StatementStatus.Draft, null, null, "PVI-HS-401", "PVI-TT-401");
        await EnsureStatementAsync("DS-2026-GHN01", "VC-GHN", t.AddDays(-25), t.AddDays(-8), StatementStatus.Confirmed, DateTime.UtcNow.AddDays(-7), null, "GHN-COD-08", "GHN-CK-08");
    }

    private static async Task MigratePostgresAsync(AppDbContext db)
    {
        if (!db.Database.IsNpgsql()) return;
        var def = TenantContext.DefaultOrgId;
        var tables = new[] { "Partners", "Ledger", "Statements" };
        var sql = new List<string> {
            "CREATE TABLE IF NOT EXISTS minirec.\"Orgs\" (\"Id\" uuid PRIMARY KEY, \"Name\" text NOT NULL DEFAULT '', \"ApiKey\" text NOT NULL DEFAULT '', \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_Orgs_ApiKey\" ON minirec.\"Orgs\" (\"ApiKey\")" };
        foreach (var t in tables) sql.Add($"ALTER TABLE minirec.\"{t}\" ADD COLUMN IF NOT EXISTS \"OrgId\" uuid NOT NULL DEFAULT '{def}'");
        foreach (var s in sql) try { await db.Database.ExecuteSqlRawAsync(s); } catch (Exception ex) { Serilog.Log.Warning("MigratePostgresAsync skipped step: {Msg}", ex.Message); }
    }
}
