using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MiniReconcile.Models;

namespace MiniReconcile.Data;

public static class Seeder
{
    public static readonly Guid HcmOrgId = new("22222222-2222-2222-2222-222222222222");

    public static async Task SeedAsync(AppDbContext db)
    {
        await db.Database.EnsureCreatedAsync();
        await VinaCore.Data.VinaEfSchemaHealer.EnsureSchemaAsync(db);
        await MigrateSqliteAutoAsync(db);
        await MigratePostgresAsync(db);

        if (!await db.Orgs.AnyAsync(o => o.Id == TenantContext.DefaultOrgId))
        {
            db.Orgs.Add(new Org
            {
                Id = TenantContext.DefaultOrgId,
                Code = "HQ-HN",
                Name = "Doanh nghiệp Chuẩn — Đối soát",
                TaxCode = "0109283746",
                Address = "Tầng 8, Tòa nhà Tài chính, Cầu Giấy, Hà Nội",
                Phone = "02438889999",
                Email = "ketoan@doanhnghiepchuan.vn",
                AccountingStandard = "TT200",
                DefaultCurrency = "VND",
                LegalRepName = "Nguyễn Minh Quân",
                ApiKey = TenantContext.DefaultApiKey,
                IsActive = true
            });
            await db.SaveChangesAsync();
        }

        if (!await db.Orgs.AnyAsync(o => o.Id == HcmOrgId))
        {
            db.Orgs.Add(new Org
            {
                Id = HcmOrgId,
                Code = "CN-HCM",
                Name = "Chi nhánh TP.HCM — Sàn TMĐT & COD",
                TaxCode = "0318291045",
                Address = "128 Nguyễn Thị Minh Khai, Q.3, TP.HCM",
                Phone = "02839901188",
                Email = "finops-hcm@doanhnghiepchuan.vn",
                AccountingStandard = "TT200",
                DefaultCurrency = "VND",
                LegalRepName = "Trần Thị Thanh Hà",
                ApiKey = "rec-hcm-2026",
                IsActive = true
            });
            await db.SaveChangesAsync();
        }

        if (!await db.Partners.IgnoreQueryFilters().AnyAsync(p => p.OrgId == TenantContext.DefaultOrgId))
        {
            var t = DateTime.Today;
            var p1 = new Partner { OrgId = TenantContext.DefaultOrgId, Code = "DL001", Name = "Đại lý Đông Đô", PartnerType = "Dealer", Direction = LedgerDirection.AR, TaxCode = "0108112233", Phone = "0911000001", CreditLimit = 200_000_000, OpeningBalance = 50_000_000 };
            var p2 = new Partner { OrgId = TenantContext.DefaultOrgId, Code = "DL002", Name = "Đại lý Miền Nam", PartnerType = "Dealer", Direction = LedgerDirection.AR, TaxCode = "0309223344", Phone = "0911000002", CreditLimit = 150_000_000, OpeningBalance = 0 };
            var p3 = new Partner { OrgId = TenantContext.DefaultOrgId, Code = "DL003", Name = "Đại lý Tây Bắc", PartnerType = "Dealer", Direction = LedgerDirection.AR, TaxCode = "5600112244", Phone = "0911000003", CreditLimit = 100_000_000, OpeningBalance = 0 };
            db.Partners.AddRange(p1, p2, p3);
            await db.SaveChangesAsync();

            var l4 = new LedgerEntry { OrgId = TenantContext.DefaultOrgId, PartnerId = p2.Id, EntryDate = t.AddDays(-60), DocNo = "HD-2001", Type = LedgerType.Debit, Amount = 45_000_000, DueDate = t.AddDays(-30), Note = "Nhập xe", ChannelCode = "ERP", MatchStatus = ThreeWayMatchStatus.AutoMatched };
            var l5 = new LedgerEntry { OrgId = TenantContext.DefaultOrgId, PartnerId = p2.Id, EntryDate = t.AddDays(-25), DocNo = "PT-6001", Type = LedgerType.Credit, Amount = 45_000_000, Note = "Tất toán", ChannelCode = "BANK112", MatchStatus = ThreeWayMatchStatus.AutoMatched };
            db.Ledger.AddRange(
                new LedgerEntry { OrgId = TenantContext.DefaultOrgId, PartnerId = p1.Id, EntryDate = t.AddDays(-120), DocNo = "HD-1001", Type = LedgerType.Debit, Amount = 80_000_000, DueDate = t.AddDays(-90), Note = "Nhập lô xe Q1", ChannelCode = "ERP" },
                new LedgerEntry { OrgId = TenantContext.DefaultOrgId, PartnerId = p1.Id, EntryDate = t.AddDays(-40), DocNo = "PT-5001", Type = LedgerType.Credit, Amount = 60_000_000, Note = "Chuyển khoản", ChannelCode = "BANK112" },
                new LedgerEntry { OrgId = TenantContext.DefaultOrgId, PartnerId = p1.Id, EntryDate = t.AddDays(-20), DocNo = "HD-1042", Type = LedgerType.Debit, Amount = 30_000_000, DueDate = t.AddDays(10), Note = "Phụ tùng", ChannelCode = "ERP" },
                l4, l5,
                new LedgerEntry { OrgId = TenantContext.DefaultOrgId, PartnerId = p3.Id, EntryDate = t.AddDays(-10), DocNo = "HD-3001", Type = LedgerType.Debit, Amount = 20_000_000, DueDate = t.AddDays(20), Note = "Nhập phụ tùng", ChannelCode = "ERP" });
            await db.SaveChangesAsync();

            if (!await db.Statements.IgnoreQueryFilters().AnyAsync(s => s.OrgId == TenantContext.DefaultOrgId))
            {
                var st = new Statement
                {
                    OrgId = TenantContext.DefaultOrgId,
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
        await SeedPhase2HWorkflowDataAsync(db);
        await SeedWave23MastersAsync(db);
        await SeedHcmBranchAsync(db);
    }

    /// <summary>Backfill idempotent 10 đối tác TMĐT/Logistics/Đại lý, 28 bút toán công nợ đa tuổi nợ và 7 bảng đối soát đa trạng thái.</summary>
    public static async Task SeedRichEnterpriseDataAsync(AppDbContext db)
    {
        var orgId = TenantContext.DefaultOrgId;
        var t = DateTime.Today;

        var partnerSpecs = new (string Code, string Name, string Phone, string Email, decimal Opening, string Type, LedgerDirection Dir, decimal OpeningAp, int? ApDueDaysOffset, string? Tax, decimal CreditLimit, string? BankNo, string? BankName)[]
        {
            ("DT-TIKTOK", "TikTok Shop VN — Đối soát Ví Sàn", "02838221001", "settlement@tiktokshop.vn", 25_000_000, "Marketplace", LedgerDirection.AR, 0, null, "0316998877", 500_000_000, "19036888111", "TCB"),
            ("DT-SHOPEE", "Shopee VN — Đối soát Ví Sàn", "19001221", "finance-vn@shopee.com", 18_500_000, "Marketplace", LedgerDirection.AR, 0, null, "0313456789", 500_000_000, "1029384756", "VCB"),
            ("DT-VIETLOG", "VietLog Chính ngạch & Thông quan", "0903456789", "ketoan@vietlog.vn", 0, "Supplier", LedgerDirection.AP, 18_500_000, -45, "0107766554", 150_000_000, "001100445566", "VCB"),
            ("DL-HYD-GP", "Đại lý Hyundai Giải Phóng", "02436813968", "congno@hyundaigiaiphong.vn", 120_000_000, "Dealer", LedgerDirection.AR, 0, null, "0102345678", 400_000_000, "120100009911", "BIDV"),
            ("VC-GHTK", "Giao Hàng Tiết Kiệm (GHTK COD)", "19006092", "cod-reconcile@ghtk.co", 12_000_000, "Carrier", LedgerDirection.Both, 14_600_000, -105, "0106181807", 250_000_000, "19022334455", "TCB"),
            ("VC-GHN", "Giao Hàng Nhanh (GHN Express)", "1900636677", "doisoat@ghn.vn", 0, "Carrier", LedgerDirection.Both, 9_200_000, -15, "0311907295", 200_000_000, "2233445566", "ACB"),
            ("BH-PVI", "Tổng Công ty Bảo hiểm PVI", "02437335588", "boihoan@pvi.com.vn", 35_000_000, "Insurer", LedgerDirection.AR, 0, null, "0100151161", 300_000_000, "0451000223344", "VCB"),
            ("NPP-BACNAM", "Nhà phân phối Linh kiện Bắc Nam", "0912889900", "ar@linhkienbacnam.vn", 42_000_000, "Supplier", LedgerDirection.Both, 24_000_000, -75, "0108998811", 250_000_000, "19133445566", "TCB"),
            ("DL-HYD-PVD", "Đại lý Hyundai Phạm Văn Đồng", "02432123456", "kt@hyundaipvd.vn", 0, "Dealer", LedgerDirection.AR, 0, null, "0105566778", 300_000_000, "215100008899", "BIDV"),
            ("DN-B2B-TC", "Khối Quà tặng B2B TechCorp VN", "02839901122", "procurement@techcorp.vn", 15_000_000, "B2B", LedgerDirection.AR, 0, null, "0314455667", 500_000_000, "0071000889900", "VCB")
        };

        var partnerMap = (await db.Partners.IgnoreQueryFilters().Where(p => p.OrgId == orgId).ToListAsync())
            .GroupBy(p => p.Code, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var changed = false;
        foreach (var spec in partnerSpecs)
        {
            if (!partnerMap.TryGetValue(spec.Code, out var existing))
            {
                var p = new Partner
                {
                    OrgId = orgId, Code = spec.Code, Name = spec.Name, Phone = spec.Phone, Email = spec.Email,
                    OpeningBalance = spec.Opening, PartnerType = spec.Type, Direction = spec.Dir,
                    OpeningApBalance = spec.OpeningAp,
                    OpeningApDueDate = spec.ApDueDaysOffset.HasValue ? t.AddDays(spec.ApDueDaysOffset.Value) : null,
                    TaxCode = spec.Tax, CreditLimit = spec.CreditLimit, BankAccountNo = spec.BankNo, BankName = spec.BankName,
                    Status = spec.Code == "DL-HYD-GP" ? "CreditHold" : "Active"
                };
                db.Partners.Add(p);
                partnerMap[spec.Code] = p;
                changed = true;
            }
            else if (existing.OpeningApBalance == 0 && spec.OpeningAp > 0)
            {
                existing.PartnerType = spec.Type;
                existing.Direction = spec.Dir;
                existing.OpeningApBalance = spec.OpeningAp;
                existing.OpeningApDueDate = spec.ApDueDaysOffset.HasValue ? t.AddDays(spec.ApDueDaysOffset.Value) : null;
                existing.TaxCode ??= spec.Tax;
                if (existing.CreditLimit == 0) existing.CreditLimit = spec.CreditLimit;
                existing.BankAccountNo ??= spec.BankNo;
                existing.BankName ??= spec.BankName;
                changed = true;
            }
        }
        if (changed) await db.SaveChangesAsync();

        var existingLedger = (await db.Ledger.IgnoreQueryFilters().Where(e => e.OrgId == orgId)
            .Select(e => new { e.PartnerId, e.DocNo }).ToListAsync())
            .Select(e => $"{e.PartnerId}|{e.DocNo.ToUpperInvariant()}")
            .ToHashSet();

        LedgerEntry MakeLedger(string partnerCode, int daysAgo, string docNo, LedgerType type, decimal amount, int? dueDaysOffset, string note, string ch = "ERP", LedgerDirection dir = LedgerDirection.AR)
            => new()
            {
                OrgId = orgId,
                PartnerId = partnerMap[partnerCode].Id,
                EntryDate = t.AddDays(-daysAgo),
                DocNo = docNo,
                Type = type,
                Direction = dir,
                Amount = amount,
                DueDate = dueDaysOffset.HasValue ? t.AddDays(dueDaysOffset.Value) : null,
                Note = note,
                ChannelCode = ch
            };

        var richEntries = new List<LedgerEntry>
        {
            MakeLedger("DT-TIKTOK", 35, "TT-INV-2601", LedgerType.Debit, 154_000_000, -15, "Doanh thu đơn hàng TikTok Shop kỳ T11", "TIKTOK"),
            MakeLedger("DT-TIKTOK", 28, "TT-PAY-2601", LedgerType.Credit, 145_000_000, null, "Giải ngân ví TikTok Shop đợt 1", "TIKTOK"),
            MakeLedger("DT-TIKTOK", 10, "TT-INV-2602", LedgerType.Debit, 92_500_000, 10, "Doanh thu đơn hàng Mega Live 12/12", "TIKTOK"),
            MakeLedger("DT-TIKTOK", 4, "TT-PAY-2602", LedgerType.Credit, 50_000_000, null, "Giải ngân ví TikTok Shop đợt 2", "TIKTOK"),

            MakeLedger("DT-SHOPEE", 45, "SP-INV-2601", LedgerType.Debit, 110_000_000, -25, "Doanh thu Shopee Mall đợt 1", "SHOPEE"),
            MakeLedger("DT-SHOPEE", 32, "SP-PAY-2601", LedgerType.Credit, 98_500_000, null, "Giải ngân ví Shopee đợt 1", "SHOPEE"),
            MakeLedger("DT-SHOPEE", 14, "SP-INV-2602", LedgerType.Debit, 68_000_000, 6, "Doanh thu Shopee Mall đợt 2", "SHOPEE"),

            MakeLedger("DT-VIETLOG", 50, "VL-HD-091", LedgerType.Debit, 48_000_000, -20, "Cước vận chuyển tiểu ngạch -> chính ngạch lô Đèn", "ERP", LedgerDirection.AP),
            MakeLedger("DT-VIETLOG", 38, "VL-UNC-091", LedgerType.Credit, 48_000_000, null, "Thanh toán đủ cước & phí hải quan", "BANK112", LedgerDirection.AP),
            MakeLedger("DT-VIETLOG", 12, "VL-HD-108", LedgerType.Debit, 34_500_000, 18, "Cước cont Cát Lái lô Hub USB-C", "ERP", LedgerDirection.AP),

            MakeLedger("DL-HYD-GP", 130, "GP-HD-001", LedgerType.Debit, 280_000_000, -95, "Xuất lô phụ tùng & xe Creta Q3", "ERP"),
            MakeLedger("DL-HYD-GP", 85, "GP-PT-001", LedgerType.Credit, 200_000_000, null, "Thanh toán công nợ đợt 1", "BANK112"),
            MakeLedger("DL-HYD-GP", 65, "GP-HD-018", LedgerType.Debit, 95_000_000, -35, "Lô phụ tùng bảo dưỡng RO tháng 10", "ERP"),
            MakeLedger("DL-HYD-GP", 18, "GP-HD-029", LedgerType.Debit, 62_000_000, 12, "Xuất ắc quy AGM & má phanh gốm", "ERP"),

            MakeLedger("VC-GHTK", 40, "GHTK-COD-11", LedgerType.Debit, 76_400_000, -10, "Tiền thu hộ COD 420 đơn giao thành công", "GHTK"),
            MakeLedger("VC-GHTK", 22, "GHTK-CK-11", LedgerType.Credit, 70_000_000, null, "Đối soát chuyển khoản COD GHTK kỳ 1", "GHTK"),
            MakeLedger("VC-GHTK", 7, "GHTK-COD-12", LedgerType.Debit, 54_200_000, 8, "Tiền thu hộ COD tuần 1/12", "GHTK"),

            MakeLedger("VC-GHN", 20, "GHN-COD-08", LedgerType.Debit, 39_800_000, 5, "Tiền thu hộ COD miền Bắc", "GHN"),
            MakeLedger("VC-GHN", 10, "GHN-CK-08", LedgerType.Credit, 39_800_000, null, "Tất toán COD GHN đúng hạn", "GHN"),
            MakeLedger("VC-GHN", 5, "GHN-COD-12", LedgerType.Debit, 28_600_000, 15, "Tiền thu hộ COD đợt 12", "GHN"),

            MakeLedger("BH-PVI", 75, "PVI-HS-401", LedgerType.Debit, 64_000_000, -45, "Hồ sơ bồi thường đồng sơn SantaFe", "ERP"),
            MakeLedger("BH-PVI", 40, "PVI-TT-401", LedgerType.Credit, 50_000_000, null, "PVI giải ngân bồi thường đợt 1", "BANK112"),
            MakeLedger("BH-PVI", 15, "PVI-HS-419", LedgerType.Debit, 29_500_000, 15, "Hồ sơ bảo hiểm thân vỏ Creta", "ERP"),

            MakeLedger("NPP-BACNAM", 95, "BN-HD-112", LedgerType.Debit, 88_000_000, -65, "Đơn sỉ B2B Đèn màn hình & Hub MOQ 200", "ERP"),
            MakeLedger("NPP-BACNAM", 55, "BN-PT-112", LedgerType.Credit, 65_000_000, null, "Chuyển khoản công nợ Bắc Nam", "BANK112"),
            MakeLedger("NPP-BACNAM", 25, "BN-HD-130", LedgerType.Debit, 54_000_000, -5, "Đơn sỉ Giá đỡ màn hình Dual Arm", "ERP"),

            MakeLedger("DL-HYD-PVD", 30, "PVD-HD-05", LedgerType.Debit, 115_000_000, 0, "Phụ tùng bảo dưỡng định kỳ 40.000km", "ERP"),
            MakeLedger("DN-B2B-TC", 16, "TC-B2B-09", LedgerType.Debit, 185_000_000, 14, "Đơn hàng 500 Bộ Quà tặng Doanh nghiệp Tech Kit", "ERP")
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

    public static async Task SeedPhase2HWorkflowDataAsync(AppDbContext db)
    {
        var orgId = TenantContext.DefaultOrgId;
        var t = DateTime.Today;
        var partners = await db.Partners.IgnoreQueryFilters().Where(p => p.OrgId == orgId).ToDictionaryAsync(p => p.Code);
        var entries = await db.Ledger.IgnoreQueryFilters().Where(e => e.OrgId == orgId).ToDictionaryAsync(e => e.DocNo);

        // 1. Matching Tolerance Rules
        if (!await db.MatchingToleranceRules.IgnoreQueryFilters().AnyAsync(r => r.OrgId == orgId))
        {
            db.MatchingToleranceRules.AddRange(
                new MatchingToleranceRule
                {
                    OrgId = orgId, Code = "TOL-BANK-112", Name = "Khớp Sao kê Ngân hàng 112 (Phí CK <= 5.000đ)",
                    Scope = "Bank", Priority = 1, MaxAmountToleranceVnd = 5_000m, MaxPctTolerance = 0.20m,
                    DateWindowDays = 3, AutoWriteOffFeeDiff = true, GlAccountCode = "6425", IsActive = true
                },
                new MatchingToleranceRule
                {
                    OrgId = orgId, Code = "TOL-MKT-3WAY", Name = "Khớp 3 Chiều Sàn TMĐT (Shopee/TikTok <= 10.000đ | 0.5%)",
                    Scope = "Marketplace", Priority = 2, MaxAmountToleranceVnd = 10_000m, MaxPctTolerance = 0.50m,
                    DateWindowDays = 5, AutoWriteOffFeeDiff = true, GlAccountCode = "6418", IsActive = true
                },
                new MatchingToleranceRule
                {
                    OrgId = orgId, Code = "TOL-COD-NVC", Name = "Khớp Vận đơn COD (GHTK/GHN <= 5.000đ | 0.3%)",
                    Scope = "COD", Priority = 3, MaxAmountToleranceVnd = 5_000m, MaxPctTolerance = 0.30m,
                    DateWindowDays = 4, AutoWriteOffFeeDiff = true, GlAccountCode = "6425", IsActive = true
                }
            );
            await db.SaveChangesAsync();
        }

        // 2. Bank Statement Lines & Platform/COD Lines (3-Way matching demo + auto-matchable pairs + exceptions)
        if (!await db.BankStatementLines.IgnoreQueryFilters().AnyAsync(b => b.OrgId == orgId))
        {
            var pShopee = partners.GetValueOrDefault("DT-SHOPEE");
            var pTikTok = partners.GetValueOrDefault("DT-TIKTOK");
            var pGhtk = partners.GetValueOrDefault("VC-GHTK");
            var pGhn = partners.GetValueOrDefault("VC-GHN");
            var pHydGp = partners.GetValueOrDefault("DL-HYD-GP");
            var pPvd = partners.GetValueOrDefault("DL-HYD-PVD");
            var pTc = partners.GetValueOrDefault("DN-B2B-TC");

            var b1 = new BankStatementLine
            {
                OrgId = orgId, BankCode = "VCB", AccountNumber = "0011008899123",
                TransactionDate = t.AddDays(-28), ValueDate = t.AddDays(-28), BankRefNo = "VCB-TT-2601",
                PartnerId = pTikTok?.Id, PartnerCode = "DT-TIKTOK", CounterpartyName = "TIKTOK PTE LTD",
                Description = "TIKTOK SHOP GIAI NGAN KY T11 TT-PAY-2601", Amount = 145_000_000m,
                ParsedDocNo = "TT-PAY-2601", MatchStatus = ThreeWayMatchStatus.AutoMatched, MatchedGroupCode = "3W-SEED-01",
                MatchedLedgerEntryId = entries.GetValueOrDefault("TT-PAY-2601")?.Id
            };
            var b2 = new BankStatementLine
            {
                OrgId = orgId, BankCode = "TCB", AccountNumber = "1903668899001",
                TransactionDate = t.AddDays(-10), ValueDate = t.AddDays(-10), BankRefNo = "TCB-GHN-08",
                PartnerId = pGhn?.Id, PartnerCode = "VC-GHN", CounterpartyName = "CONG TY GIAO HANG NHANH",
                Description = "GHN CHUYEN KHOAN COD DOT 08 GHN-CK-08", Amount = 39_800_000m,
                ParsedDocNo = "GHN-CK-08", MatchStatus = ThreeWayMatchStatus.AutoMatched, MatchedGroupCode = "3W-SEED-02",
                MatchedLedgerEntryId = entries.GetValueOrDefault("GHN-CK-08")?.Id
            };
            // Ready to Auto-Match exact 3-way: TikTok đợt 2 (Bank <-> Platform <-> Ledger TT-PAY-2602 = 50,000,000)
            var b3 = new BankStatementLine
            {
                OrgId = orgId, BankCode = "VCB", AccountNumber = "0011008899123",
                TransactionDate = t.AddDays(-4), ValueDate = t.AddDays(-4), BankRefNo = "VCB-TT-2602",
                PartnerId = pTikTok?.Id, PartnerCode = "DT-TIKTOK", CounterpartyName = "TIKTOK PTE LTD",
                Description = "TT-PAY-2602 TIKTOK MEGA LIVE 12/12", Amount = 50_000_000m,
                ParsedDocNo = "TT-PAY-2602", MatchStatus = ThreeWayMatchStatus.Unmatched
            };
            // Ready to Auto-Match WITH TOLERANCE (diff 3,300 VND <= 5,000đ): GHN COD 12
            var b4 = new BankStatementLine
            {
                OrgId = orgId, BankCode = "TCB", AccountNumber = "1903668899001",
                TransactionDate = t.AddDays(-4), ValueDate = t.AddDays(-4), BankRefNo = "TCB-GHN-12",
                PartnerId = pGhn?.Id, PartnerCode = "VC-GHN", CounterpartyName = "CONG TY GIAO HANG NHANH",
                Description = "GHN-COD-12 THANH TOAN COD DOT 12 (TRU PHI CK 3.300)", Amount = 28_596_700m,
                ParsedDocNo = "GHN-COD-12", MatchStatus = ThreeWayMatchStatus.Unmatched
            };
            // Out-of-tolerance Discrepancy (diff 2,500,000 VND PiShip dispute on Shopee)
            var b5 = new BankStatementLine
            {
                OrgId = orgId, BankCode = "VCB", AccountNumber = "0011008899123",
                TransactionDate = t.AddDays(-32), ValueDate = t.AddDays(-32), BankRefNo = "VCB-SP-2601",
                PartnerId = pShopee?.Id, PartnerCode = "DT-SHOPEE", CounterpartyName = "SHOPEE VIETNAM",
                Description = "SHOPEE PAYOUT SP-PAY-2601 LECH PHI PISHIP", Amount = 96_000_000m,
                ParsedDocNo = "SP-PAY-2601", MatchStatus = ThreeWayMatchStatus.Disputed, VarianceAmount = 2_500_000m,
                MatchedLedgerEntryId = entries.GetValueOrDefault("SP-PAY-2601")?.Id
            };
            // Ready to match B2B Bank <-> Ledger (Hyundai PVD partial payment or TechCorp)
            var b6 = new BankStatementLine
            {
                OrgId = orgId, BankCode = "BIDV", AccountNumber = "215100008899",
                TransactionDate = t.AddDays(-2), ValueDate = t.AddDays(-2), BankRefNo = "BIDV-PVD-05",
                PartnerId = pPvd?.Id, PartnerCode = "DL-HYD-PVD", CounterpartyName = "HYUNDAI PHAM VAN DONG",
                Description = "CK THANH TOAN HD PVD-HD-05", Amount = 115_000_000m,
                ParsedDocNo = "PVD-HD-05", MatchStatus = ThreeWayMatchStatus.Unmatched
            };
            // GHTK COD 12 missing 6,400,000 (54,200,000 vs 47,800,000) -> Out-of-tolerance
            var b7 = new BankStatementLine
            {
                OrgId = orgId, BankCode = "TCB", AccountNumber = "1903668899001",
                TransactionDate = t.AddDays(-6), ValueDate = t.AddDays(-6), BankRefNo = "TCB-GHTK-12",
                PartnerId = pGhtk?.Id, PartnerCode = "VC-GHTK", CounterpartyName = "GHTK JSC",
                Description = "GHTK-COD-12 GIAI NGAN COD TUAN 1/12", Amount = 47_800_000m,
                ParsedDocNo = "GHTK-COD-12", MatchStatus = ThreeWayMatchStatus.Unmatched
            };
            // Unidentified cash 3388
            var b8 = new BankStatementLine
            {
                OrgId = orgId, BankCode = "ACB", AccountNumber = "8899112233",
                TransactionDate = t.AddDays(-1), ValueDate = t.AddDays(-1), BankRefNo = "ACB-SUSP-3388",
                PartnerId = null, PartnerCode = null, CounterpartyName = "NGUYEN VAN HUNG",
                Description = "CHUYEN KHOAN TIEN HANG KHONG GHI MA HD (TREO 3388)", Amount = 12_450_000m,
                ParsedDocNo = null, MatchStatus = ThreeWayMatchStatus.Unmatched
            };

            db.BankStatementLines.AddRange(b1, b2, b3, b4, b5, b6, b7, b8);
            await db.SaveChangesAsync();

            var p1 = new PlatformCodLine
            {
                OrgId = orgId, SourceType = "Marketplace", PlatformCode = "TIKTOK", OrderCode = "TT-PAY-2601",
                TrackingNo = "TT-SETTLE-2601", PartnerId = pTikTok?.Id, OrderDate = t.AddDays(-35), SettlementDate = t.AddDays(-28),
                GrossAmount = 154_000_000m, PlatformFee = 6_690_000m, TaxWithheld = 2_310_000m, NetPayoutAmount = 145_000_000m,
                BankRefNo = "VCB-TT-2601", MatchStatus = ThreeWayMatchStatus.AutoMatched, MatchedGroupCode = "3W-SEED-01",
                MatchedBankLineId = b1.Id, MatchedLedgerEntryId = entries.GetValueOrDefault("TT-PAY-2601")?.Id
            };
            var p2 = new PlatformCodLine
            {
                OrgId = orgId, SourceType = "COD", PlatformCode = "GHN", OrderCode = "GHN-CK-08",
                TrackingNo = "AWB-GHN-08001", PartnerId = pGhn?.Id, OrderDate = t.AddDays(-20), SettlementDate = t.AddDays(-10),
                GrossAmount = 41_200_000m, PlatformFee = 1_400_000m, TaxWithheld = 0m, NetPayoutAmount = 39_800_000m,
                BankRefNo = "TCB-GHN-08", MatchStatus = ThreeWayMatchStatus.AutoMatched, MatchedGroupCode = "3W-SEED-02",
                MatchedBankLineId = b2.Id, MatchedLedgerEntryId = entries.GetValueOrDefault("GHN-CK-08")?.Id
            };
            var p3 = new PlatformCodLine
            {
                OrgId = orgId, SourceType = "Marketplace", PlatformCode = "TIKTOK", OrderCode = "TT-PAY-2602",
                TrackingNo = "TT-SETTLE-2602", PartnerId = pTikTok?.Id, OrderDate = t.AddDays(-10), SettlementDate = t.AddDays(-4),
                GrossAmount = 53_800_000m, PlatformFee = 2_993_000m, TaxWithheld = 807_000m, NetPayoutAmount = 50_000_000m,
                BankRefNo = "VCB-TT-2602", MatchStatus = ThreeWayMatchStatus.Unmatched
            };
            var p4 = new PlatformCodLine
            {
                OrgId = orgId, SourceType = "COD", PlatformCode = "GHN", OrderCode = "GHN-COD-12",
                TrackingNo = "AWB-GHN-12045", PartnerId = pGhn?.Id, OrderDate = t.AddDays(-5), SettlementDate = t.AddDays(-4),
                GrossAmount = 29_950_000m, PlatformFee = 1_350_000m, TaxWithheld = 0m, NetPayoutAmount = 28_600_000m,
                BankRefNo = "TCB-GHN-12", MatchStatus = ThreeWayMatchStatus.Unmatched
            };
            var p5 = new PlatformCodLine
            {
                OrgId = orgId, SourceType = "Marketplace", PlatformCode = "SHOPEE", OrderCode = "SP-PAY-2601",
                TrackingNo = "SP-SETTLE-2601", PartnerId = pShopee?.Id, OrderDate = t.AddDays(-45), SettlementDate = t.AddDays(-32),
                GrossAmount = 110_000_000m, PlatformFee = 9_850_000m, TaxWithheld = 1_650_000m, NetPayoutAmount = 98_500_000m,
                BankRefNo = "VCB-SP-2601", MatchStatus = ThreeWayMatchStatus.Disputed, VarianceAmount = 2_500_000m,
                MatchedBankLineId = b5.Id, MatchedLedgerEntryId = entries.GetValueOrDefault("SP-PAY-2601")?.Id,
                DiscrepancyReason = "Sàn khấu trừ thừa phí hoàn PiShip 2.500.000đ"
            };
            var p6 = new PlatformCodLine
            {
                OrgId = orgId, SourceType = "COD", PlatformCode = "GHTK", OrderCode = "GHTK-COD-12",
                TrackingNo = "AWB-GHTK-88210", PartnerId = pGhtk?.Id, OrderDate = t.AddDays(-7), SettlementDate = t.AddDays(-6),
                GrossAmount = 56_800_000m, PlatformFee = 2_600_000m, TaxWithheld = 0m, NetPayoutAmount = 54_200_000m,
                BankRefNo = "TCB-GHTK-12", MatchStatus = ThreeWayMatchStatus.Unmatched,
                DiscrepancyReason = "Chênh 6.400.000đ nghi vấn treo COD bưu cục"
            };
            var p7 = new PlatformCodLine
            {
                OrgId = orgId, SourceType = "Marketplace", PlatformCode = "SHOPEE", OrderCode = "SP-INV-2602",
                TrackingNo = "SP-SETTLE-2602", PartnerId = pShopee?.Id, OrderDate = t.AddDays(-14), SettlementDate = t.AddDays(-2),
                GrossAmount = 68_000_000m, PlatformFee = 4_200_000m, TaxWithheld = 1_020_000m, NetPayoutAmount = 62_780_000m,
                BankRefNo = null, MatchStatus = ThreeWayMatchStatus.Unmatched,
                DiscrepancyReason = "Đã quyết toán ví Shopee nhưng chưa về TK 112"
            };

            db.PlatformCodLines.AddRange(p1, p2, p3, p4, p5, p6, p7);
            await db.SaveChangesAsync();

            b1.MatchedCodLineId = p1.Id;
            b2.MatchedCodLineId = p2.Id;
            b5.MatchedCodLineId = p5.Id;
            if (entries.TryGetValue("TT-PAY-2601", out var eTt1)) { eTt1.MatchStatus = ThreeWayMatchStatus.AutoMatched; eTt1.MatchGroupCode = "3W-SEED-01"; }
            if (entries.TryGetValue("GHN-CK-08", out var eGhn1)) { eGhn1.MatchStatus = ThreeWayMatchStatus.AutoMatched; eGhn1.MatchGroupCode = "3W-SEED-02"; }
            if (entries.TryGetValue("SP-PAY-2601", out var eSp1)) { eSp1.MatchStatus = ThreeWayMatchStatus.Disputed; }
            await db.SaveChangesAsync();
        }

        // 3. Dispute Tickets (Unmatched -> Investigating -> Disputed -> Resolved / WriteOff)
        if (!await db.DisputeTickets.IgnoreQueryFilters().AnyAsync(d => d.OrgId == orgId))
        {
            var pShopee = partners.GetValueOrDefault("DT-SHOPEE");
            var pGhtk = partners.GetValueOrDefault("VC-GHTK");
            var pHydGp = partners.GetValueOrDefault("DL-HYD-GP");
            var pTikTok = partners.GetValueOrDefault("DT-TIKTOK");
            var pGhn = partners.GetValueOrDefault("VC-GHN");

            string MakeLog(string actor, string action, string? fromSt, string toSt, string note) =>
                JsonSerializer.Serialize(new[]
                {
                    new { at = DateTime.UtcNow.AddHours(-12), actor, action, fromStatus = fromSt, toStatus = toSt, note }
                });

            db.DisputeTickets.AddRange(
                new DisputeTicket
                {
                    OrgId = orgId, TicketNo = "DSP-2026-001",
                    Title = "Shopee Mall khấu trừ thừa phí hoàn PiShip kỳ T11",
                    PartnerId = pShopee?.Id, PartnerCode = "DT-SHOPEE", PartnerName = pShopee?.Name,
                    SourceChannel = "Shopee", RefDocNo = "SP-PAY-2601",
                    DiscrepancyAmount = 2_500_000m, ReasonCode = "FEE_DIFF",
                    Status = DisputeStatus.Disputed,
                    SlaDueAt = DateTime.UtcNow.AddHours(18), AssignedTo = "Nguyễn Lan Anh (Đối soát Sàn)",
                    ResolutionNote = "Đã gửi 42 mã AWB đơn hoàn trả hàng miễn phí lên cổng Shopee Seller Support",
                    ActivityLogJson = MakeLog("Nguyễn Lan Anh", "Gửi khiếu nại lên Sàn", "Investigating", "Disputed", "Đính kèm bảng kê 42 vận đơn hoàn miễn phí PiShip"),
                    CreatedAt = DateTime.UtcNow.AddDays(-3), UpdatedAt = DateTime.UtcNow.AddHours(-10)
                },
                new DisputeTicket
                {
                    OrgId = orgId, TicketNo = "DSP-2026-002",
                    Title = "Khoản tiền lạ chưa định danh TK 112 ACB (Treo 3388)",
                    PartnerId = null, PartnerCode = null, PartnerName = "Khách lẻ chuyển khoản không ghi mã",
                    SourceChannel = "Bank", RefDocNo = "ACB-SUSP-3388",
                    DiscrepancyAmount = 12_450_000m, ReasonCode = "UNIDENTIFIED",
                    Status = DisputeStatus.Unmatched,
                    SlaDueAt = DateTime.UtcNow.AddHours(36), AssignedTo = "Phạm Văn Hùng (Kế toán NH)",
                    ActivityLogJson = MakeLog("Hệ thống 3-Way", "Phát hiện tiền treo 3388", null, "Unmatched", "Chưa tìm thấy hóa đơn đối ứng trên sổ cái ERP"),
                    CreatedAt = DateTime.UtcNow.AddDays(-1), UpdatedAt = DateTime.UtcNow.AddDays(-1)
                },
                new DisputeTicket
                {
                    OrgId = orgId, TicketNo = "DSP-2026-003",
                    Title = "Đối soát Hyundai Giải Phóng — Lệch lịch thanh toán lô RO tháng 10",
                    PartnerId = pHydGp?.Id, PartnerCode = "DL-HYD-GP", PartnerName = pHydGp?.Name,
                    SourceChannel = "Ledger", RefDocNo = "GP-HD-018",
                    DiscrepancyAmount = 15_000_000m, ReasonCode = "SHORT_PAY",
                    Status = DisputeStatus.Investigating,
                    SlaDueAt = DateTime.UtcNow.AddHours(-6), // SLA breached demo
                    AssignedTo = "Lê Thị Minh (Kế toán Công nợ)",
                    ActivityLogJson = MakeLog("Lê Thị Minh", "Tiếp nhận điều tra", "Unmatched", "Investigating", "Đang đối chiếu ủy nhiệm chi BIDV của đại lý"),
                    CreatedAt = DateTime.UtcNow.AddDays(-4), UpdatedAt = DateTime.UtcNow.AddHours(-20)
                },
                new DisputeTicket
                {
                    OrgId = orgId, TicketNo = "DSP-2026-004",
                    Title = "TikTok Shop bù hoàn phí vận chuyển đơn hủy ngang đợt 1",
                    PartnerId = pTikTok?.Id, PartnerCode = "DT-TIKTOK", PartnerName = pTikTok?.Name,
                    SourceChannel = "TikTok", RefDocNo = "TT-PAY-2601",
                    DiscrepancyAmount = 1_850_000m, ReasonCode = "FEE_DIFF",
                    Status = DisputeStatus.Resolved,
                    SlaDueAt = DateTime.UtcNow.AddDays(-2), AssignedTo = "Nguyễn Lan Anh (Đối soát Sàn)",
                    ResolutionNote = "TikTok đã hoàn bổ sung 1.850.000đ vào kỳ quyết toán kế tiếp",
                    ActivityLogJson = MakeLog("Kế toán trưởng", "Xác nhận hoàn tất", "Disputed", "Resolved", "Đã nhận đủ tiền bồi hoàn qua ví TikTok"),
                    ResolvedAt = DateTime.UtcNow.AddDays(-1), CreatedAt = DateTime.UtcNow.AddDays(-6), UpdatedAt = DateTime.UtcNow.AddDays(-1)
                },
                new DisputeTicket
                {
                    OrgId = orgId, TicketNo = "DSP-2026-005",
                    Title = "Xử lý chênh lệch phí chuyển khoản liên ngân hàng GHN đợt 08",
                    PartnerId = pGhn?.Id, PartnerCode = "VC-GHN", PartnerName = pGhn?.Name,
                    SourceChannel = "GHN", RefDocNo = "GHN-CK-08",
                    DiscrepancyAmount = 4_400m, ReasonCode = "BANK_FEE",
                    Status = DisputeStatus.WriteOff,
                    SlaDueAt = DateTime.UtcNow.AddDays(-4), AssignedTo = "Phạm Văn Hùng (Kế toán NH)",
                    WriteOffGlCode = "6425",
                    ResolutionNote = "Chênh lệch phí chuyển khoản nhỏ hơn dung sai 5.000đ, hạch toán chi phí QLDN TK 6425",
                    ActivityLogJson = MakeLog("Kế toán trưởng", "Duyệt xóa lệch (Write-Off)", "Investigating", "WriteOff", "Hạch toán TK 6425 — Chi phí dịch vụ ngân hàng"),
                    ResolvedAt = DateTime.UtcNow.AddDays(-3), CreatedAt = DateTime.UtcNow.AddDays(-5), UpdatedAt = DateTime.UtcNow.AddDays(-3)
                }
            );
            await db.SaveChangesAsync();
        }
    }

    private static async Task SeedHcmBranchAsync(AppDbContext db)
    {
        if (await db.Partners.IgnoreQueryFilters().AnyAsync(p => p.OrgId == HcmOrgId)) return;
        db.ActAs(HcmOrgId);
        try
        {
        var t = DateTime.Today;
        var p1 = new Partner
        {
            OrgId = HcmOrgId, Code = "HCM-SP-01", Name = "Gian hàng Shopee Mall Miền Nam",
            PartnerType = "Marketplace", Direction = LedgerDirection.AR, Phone = "02838229900",
            Email = "shop-hcm@shopee.vn", OpeningBalance = 45_000_000m, CreditLimit = 400_000_000m
        };
        var p2 = new Partner
        {
            OrgId = HcmOrgId, Code = "HCM-GHN-01", Name = "GHN Hub Quận 7 TP.HCM",
            PartnerType = "Carrier", Direction = LedgerDirection.Both, Phone = "1900636677",
            Email = "hubq7@ghn.vn", OpeningBalance = 18_000_000m, OpeningApBalance = 6_500_000m,
            OpeningApDueDate = t.AddDays(-25), CreditLimit = 200_000_000m
        };
        db.Partners.AddRange(p1, p2);
        await db.SaveChangesAsync();

        db.Ledger.AddRange(
            new LedgerEntry { OrgId = HcmOrgId, PartnerId = p1.Id, EntryDate = t.AddDays(-18), DocNo = "HCM-SP-101", Type = LedgerType.Debit, Amount = 86_000_000m, DueDate = t.AddDays(-3), Note = "Đơn hàng Shopee 11.11 HCM", ChannelCode = "SHOPEE" },
            new LedgerEntry { OrgId = HcmOrgId, PartnerId = p2.Id, EntryDate = t.AddDays(-9), DocNo = "HCM-GHN-201", Type = LedgerType.Debit, Amount = 32_500_000m, DueDate = t.AddDays(12), Note = "Thu hộ COD nội thành TP.HCM", ChannelCode = "GHN" }
        );
        db.MatchingToleranceRules.Add(new MatchingToleranceRule
        {
            OrgId = HcmOrgId, Code = "TOL-HCM-01", Name = "Dung sai Sàn HCM (<= 5.000đ)",
            Scope = "All", Priority = 1, MaxAmountToleranceVnd = 5_000m, MaxPctTolerance = 0.5m, DateWindowDays = 3, IsActive = true
        });
        await db.SaveChangesAsync();
        }
        finally { db.ActAs(TenantContext.DefaultOrgId); }
    }

    private static async Task SeedWave23MastersAsync(AppDbContext db)
    {
        var orgId = TenantContext.DefaultOrgId;
        var t = DateTime.Today;
        var partners = await db.Partners.IgnoreQueryFilters().Where(p => p.OrgId == orgId).ToDictionaryAsync(p => p.Code);
        var stmts = await db.Statements.IgnoreQueryFilters().Where(s => s.OrgId == orgId).ToListAsync();

        if (!await db.BankAccounts.IgnoreQueryFilters().AnyAsync(b => b.OrgId == orgId))
        {
            db.BankAccounts.AddRange(
                new BankAccount { OrgId = orgId, Code = "VCB-1121", AccountName = "Vietcombank Thanh toán chính", BankBin = "970436", BankName = "Vietcombank", AccountNumber = "0011008899123", AccountType = "Bank", OpeningBalance = 420_000_000m, LastStatementBalance = 665_000_000m, LastStatementDate = t.AddDays(-1), GlAccountCode = "1121", VietQrEnabled = true },
                new BankAccount { OrgId = orgId, Code = "TCB-1122", AccountName = "Techcombank Chuyên thu Sàn/COD", BankBin = "970407", BankName = "Techcombank", AccountNumber = "1903668899001", AccountType = "Bank", OpeningBalance = 185_000_000m, LastStatementBalance = 262_600_000m, LastStatementDate = t.AddDays(-1), GlAccountCode = "11212", VietQrEnabled = true },
                new BankAccount { OrgId = orgId, Code = "ACB-1123", AccountName = "ACB Giao dịch Đại lý", BankBin = "970416", BankName = "ACB", AccountNumber = "8899112233", AccountType = "Bank", OpeningBalance = 64_000_000m, LastStatementBalance = 76_450_000m, LastStatementDate = t.AddDays(-1), GlAccountCode = "11213", VietQrEnabled = true },
                new BankAccount { OrgId = orgId, Code = "VNPAY-GW", AccountName = "Cổng thanh toán VNPay QR", BankBin = "970436", BankName = "VNPay", AccountNumber = "MERCHANT-VN-01", AccountType = "PaymentGateway", OpeningBalance = 12_000_000m, LastStatementBalance = 38_400_000m, LastStatementDate = t, GlAccountCode = "11214", VietQrEnabled = true },
                new BankAccount { OrgId = orgId, Code = "MOMO-GW", AccountName = "Ví doanh nghiệp MoMo", BankBin = "970400", BankName = "MoMo Business", AccountNumber = "MOMO-CORP-88", AccountType = "EWallet", OpeningBalance = 8_500_000m, LastStatementBalance = 21_900_000m, LastStatementDate = t, GlAccountCode = "11215", VietQrEnabled = false }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.MarketplaceChannels.IgnoreQueryFilters().AnyAsync(m => m.OrgId == orgId))
        {
            db.MarketplaceChannels.AddRange(
                new MarketplaceChannel { OrgId = orgId, ChannelCode = "SHOPEE", ShopCode = "SHOPEE-MAIN", ShopName = "Shopee Mall Official Store", PartnerId = partners.GetValueOrDefault("DT-SHOPEE")?.Id, SettlementBankCode = "VCB", PayoutCycleDays = 7, CommissionPct = 4.00m, PaymentFeePct = 2.95m, ServiceFeePct = 2.00m, WithholdVatPct = 1.00m, WithholdPitPct = 0.50m },
                new MarketplaceChannel { OrgId = orgId, ChannelCode = "TIKTOK", ShopCode = "TIKTOK-MAIN", ShopName = "TikTok Shop Mall VN", PartnerId = partners.GetValueOrDefault("DT-TIKTOK")?.Id, SettlementBankCode = "VCB", PayoutCycleDays = 5, CommissionPct = 3.50m, PaymentFeePct = 2.00m, ServiceFeePct = 1.50m, WithholdVatPct = 1.00m, WithholdPitPct = 0.50m },
                new MarketplaceChannel { OrgId = orgId, ChannelCode = "LAZADA", ShopCode = "LAZADA-MALL", ShopName = "LazMall Flagship Store", PartnerId = partners.GetValueOrDefault("DT-SHOPEE")?.Id, SettlementBankCode = "TCB", PayoutCycleDays = 7, CommissionPct = 4.50m, PaymentFeePct = 2.50m, ServiceFeePct = 1.80m, WithholdVatPct = 1.00m, WithholdPitPct = 0.50m }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.ShippingCarriers.IgnoreQueryFilters().AnyAsync(s => s.OrgId == orgId))
        {
            db.ShippingCarriers.AddRange(
                new ShippingCarrier { OrgId = orgId, CarrierCode = "GHTK", CarrierName = "Giao Hàng Tiết Kiệm", PartnerId = partners.GetValueOrDefault("VC-GHTK")?.Id, CodCycleType = "T+3", CodSlaDays = 3, CodFeePct = 1.00m, MinCodFee = 15_000m, ReturnFeePct = 50m },
                new ShippingCarrier { OrgId = orgId, CarrierCode = "GHN", CarrierName = "Giao Hàng Nhanh", PartnerId = partners.GetValueOrDefault("VC-GHN")?.Id, CodCycleType = "3x/tuần", CodSlaDays = 3, CodFeePct = 1.10m, MinCodFee = 16_000m, ReturnFeePct = 50m },
                new ShippingCarrier { OrgId = orgId, CarrierCode = "VTP", CarrierName = "Viettel Post", CodCycleType = "Weekly", CodSlaDays = 5, CodFeePct = 0.90m, MinCodFee = 14_000m, ReturnFeePct = 40m }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.PaymentTerms.IgnoreQueryFilters().AnyAsync(p => p.OrgId == orgId))
        {
            db.PaymentTerms.AddRange(
                new PaymentTerm { OrgId = orgId, Code = "COD", Name = "Thanh toán khi giao hàng (COD)", NetDays = 3, GraceDays = 2, EarlyPayDiscountPct = 0m, LatePenaltyAnnualPct = 0m },
                new PaymentTerm { OrgId = orgId, Code = "NET15", Name = "Công nợ 15 ngày", NetDays = 15, GraceDays = 3, EarlyPayDiscountPct = 1.0m, LatePenaltyAnnualPct = 10m },
                new PaymentTerm { OrgId = orgId, Code = "NET30", Name = "Công nợ chuẩn 30 ngày", NetDays = 30, GraceDays = 5, EarlyPayDiscountPct = 0m, LatePenaltyAnnualPct = 12m, IsDefault = true },
                new PaymentTerm { OrgId = orgId, Code = "NET45", Name = "Công nợ Đại lý cấp 1 (45 ngày)", NetDays = 45, GraceDays = 7, EarlyPayDiscountPct = 0m, LatePenaltyAnnualPct = 14m }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.VarianceReasonCodes.IgnoreQueryFilters().AnyAsync(v => v.OrgId == orgId))
        {
            db.VarianceReasonCodes.AddRange(
                new VarianceReasonCode { OrgId = orgId, Code = "BANK_FEE", Name = "Phí chuyển khoản / dịch vụ ngân hàng", Category = "Fee", DefaultGlAccount = "6425", ApprovalThresholdAmount = 50_000m, SlaHours = 24 },
                new VarianceReasonCode { OrgId = orgId, Code = "FEE_DIFF", Name = "Sàn khấu trừ thừa phí hoa hồng / PiShip", Category = "Dispute", DefaultGlAccount = "6418", ApprovalThresholdAmount = 1_000_000m, SlaHours = 48, RequiresAttachment = true },
                new VarianceReasonCode { OrgId = orgId, Code = "MISSING_COD", Name = "Thiếu tiền thu hộ COD hoặc giữ quá SLA", Category = "Dispute", DefaultGlAccount = "1388", ApprovalThresholdAmount = 500_000m, SlaHours = 48, RequiresAttachment = true },
                new VarianceReasonCode { OrgId = orgId, Code = "SHORT_PAY", Name = "Đại lý / B2B thanh toán thiếu so với HĐ", Category = "Dispute", DefaultGlAccount = "131", ApprovalThresholdAmount = 1_000_000m, SlaHours = 72 },
                new VarianceReasonCode { OrgId = orgId, Code = "UNIDENTIFIED", Name = "Tiền về NH chưa định danh (Treo TK 3388)", Category = "WriteOff", DefaultGlAccount = "3388", ApprovalThresholdAmount = 500_000m, SlaHours = 48 },
                new VarianceReasonCode { OrgId = orgId, Code = "VAT_DIFF", Name = "Lệch thuế NĐ 117 / Hóa đơn >= 5tr thiếu CK", Category = "Tax", DefaultGlAccount = "1331", ApprovalThresholdAmount = 200_000m, SlaHours = 24 }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.FiscalPeriods.IgnoreQueryFilters().AnyAsync(f => f.OrgId == orgId))
        {
            var curStart = new DateTime(t.Year, t.Month, 1);
            var prev1Start = curStart.AddMonths(-1);
            var prev2Start = curStart.AddMonths(-2);
            db.FiscalPeriods.AddRange(
                new FiscalPeriod { OrgId = orgId, PeriodCode = prev2Start.ToString("yyyy-MM"), FiscalYear = prev2Start.Year, FromDate = prev2Start, ToDate = prev1Start.AddDays(-1), Status = "HardClosed", LockedBy = "chief_acc", LockedAt = DateTime.UtcNow.AddDays(-32) },
                new FiscalPeriod { OrgId = orgId, PeriodCode = prev1Start.ToString("yyyy-MM"), FiscalYear = prev1Start.Year, FromDate = prev1Start, ToDate = curStart.AddDays(-1), Status = "SoftClosed", LockedBy = "chief_acc", LockedAt = DateTime.UtcNow.AddDays(-4) },
                new FiscalPeriod { OrgId = orgId, PeriodCode = curStart.ToString("yyyy-MM"), FiscalYear = curStart.Year, FromDate = curStart, ToDate = curStart.AddMonths(1).AddDays(-1), Status = "Open" }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.ImportBatches.IgnoreQueryFilters().AnyAsync(i => i.OrgId == orgId))
        {
            db.ImportBatches.AddRange(
                new ImportBatch { OrgId = orgId, BatchNo = $"IMP-VCB-{t:yyyyMM}-01", SourceType = "Bank", ChannelCode = "VCB", FileName = "VCB_Statement_1121.csv", FileHashSha256 = "seed-vcb-hash-01", TotalRows = 3, ImportedRows = 3, DuplicateRows = 0, TotalAmount = 291_000_000m, ImportedBy = "ketoan_nh", ImportedAt = DateTime.UtcNow.AddDays(-4) },
                new ImportBatch { OrgId = orgId, BatchNo = $"IMP-MKT-{t:yyyyMM}-01", SourceType = "Marketplace", ChannelCode = "SHOPEE", FileName = "Shopee_Payout_Detail.csv", FileHashSha256 = "seed-shopee-hash-01", TotalRows = 4, ImportedRows = 4, DuplicateRows = 0, TotalAmount = 356_280_000m, ImportedBy = "recon_ops", ImportedAt = DateTime.UtcNow.AddDays(-2) },
                new ImportBatch { OrgId = orgId, BatchNo = $"IMP-COD-{t:yyyyMM}-01", SourceType = "COD", ChannelCode = "GHN", FileName = "GHN_GHTK_COD_Batch.csv", FileHashSha256 = "seed-cod-hash-01", TotalRows = 3, ImportedRows = 3, DuplicateRows = 0, TotalAmount = 122_600_000m, ImportedBy = "recon_ops", ImportedAt = DateTime.UtcNow.AddDays(-4) }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.NettingBatches.IgnoreQueryFilters().AnyAsync(n => n.OrgId == orgId))
        {
            var ghtk = partners.GetValueOrDefault("VC-GHTK");
            var bacnam = partners.GetValueOrDefault("NPP-BACNAM");
            if (ghtk != null && bacnam != null)
            {
                db.NettingBatches.AddRange(
                    new NettingBatch { OrgId = orgId, BatchNo = $"NET-{t:yyyyMM}-001", PartnerId = bacnam.Id, PartnerName = bacnam.Name, NettingDate = t.AddDays(-5), ArOffsetAmount = 18_000_000m, ApOffsetAmount = 18_000_000m, TotalOffsetAmount = 18_000_000m, Status = "Approved", MakerId = "arap_acc", CheckerId = "chief_acc", ApprovedAt = DateTime.UtcNow.AddDays(-5), Notes = "Cấn trừ công nợ 131 ↔ 331 Linh kiện Bắc Nam" },
                    new NettingBatch { OrgId = orgId, BatchNo = $"NET-{t:yyyyMM}-002", PartnerId = ghtk.Id, PartnerName = ghtk.Name, NettingDate = t.AddDays(-1), ArOffsetAmount = 12_000_000m, ApOffsetAmount = 12_000_000m, TotalOffsetAmount = 12_000_000m, Status = "Draft", MakerId = "arap_acc", Notes = "Đề xuất cấn trừ COD GHTK ↔ cước vận chuyển 331" }
                );
                await db.SaveChangesAsync();
            }
        }

        if (!await db.PartnerPortalTokens.IgnoreQueryFilters().AnyAsync(p => p.OrgId == orgId))
        {
            var sGp = stmts.FirstOrDefault(s => s.No == "DS-2026-GP01");
            var sGhtk = stmts.FirstOrDefault(s => s.No == "DS-2026-GHTK01");
            if (sGp != null)
            {
                db.PartnerPortalTokens.Add(new PartnerPortalToken
                {
                    OrgId = orgId, StatementId = sGp.Id, PartnerId = sGp.PartnerId,
                    Token = "PORTAL-GP-202601", OtpCode = System.Security.Cryptography.RandomNumberGenerator.GetInt32(100000, 1000000).ToString(), ExpiresAt = DateTime.UtcNow.AddDays(14), Status = "Active"
                });
            }
            if (sGhtk != null)
            {
                db.PartnerPortalTokens.Add(new PartnerPortalToken
                {
                    OrgId = orgId, StatementId = sGhtk.Id, PartnerId = sGhtk.PartnerId,
                    Token = "PORTAL-GHTK-202601", OtpCode = System.Security.Cryptography.RandomNumberGenerator.GetInt32(100000, 1000000).ToString(), ExpiresAt = DateTime.UtcNow.AddDays(14), Status = "Active"
                });
            }
            await db.SaveChangesAsync();
        }

        if (!await db.AuditLogs.IgnoreQueryFilters().AnyAsync(a => a.OrgId == orgId))
        {
            db.AuditLogs.AddRange(
                new AuditLog { OrgId = orgId, EntityName = "Statement", RecordId = "DS-2026-TT01", Action = "PORTAL_CONFIRM", Details = "TikTok Shop VN xác nhận đối soát số dư qua OTP Portal", Actor = "settlement@tiktokshop.vn", CreatedAt = DateTime.UtcNow.AddDays(-18) },
                new AuditLog { OrgId = orgId, EntityName = "DisputeTicket", RecordId = "DSP-2026-005", Action = "APPROVE_WRITEOFF", Details = "Duyệt Write-Off 4.400đ phí NH vào TK 6425 (Maker: ketoan_nh ≠ Checker: chief_acc)", Actor = "chief_acc", CreatedAt = DateTime.UtcNow.AddDays(-3) },
                new AuditLog { OrgId = orgId, EntityName = "FiscalPeriod", RecordId = t.AddMonths(-1).ToString("yyyy-MM"), Action = "SOFT_LOCK", Details = "Khóa mềm kỳ đối soát tháng trước", Actor = "chief_acc", CreatedAt = DateTime.UtcNow.AddDays(-4) }
            );
            await db.SaveChangesAsync();
        }
    }

    private static async Task MigrateSqliteAutoAsync(AppDbContext db)
    {
        if (!db.Database.IsSqlite()) return;
        var conn = db.Database.GetDbConnection();
        var wasOpen = conn.State == System.Data.ConnectionState.Open;
        if (!wasOpen) await conn.OpenAsync();
        try
        {
            var existingTables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table'";
                using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync()) existingTables.Add(r.GetString(0));
            }

            foreach (var et in db.Model.GetEntityTypes())
            {
                var tableName = et.GetTableName();
                if (string.IsNullOrWhiteSpace(tableName)) continue;

                var props = et.GetProperties().ToList();
                var pkCols = et.FindPrimaryKey()?.Properties.Select(p => p.GetColumnName()).ToHashSet(StringComparer.OrdinalIgnoreCase)
                    ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                if (!existingTables.Contains(tableName))
                {
                    var colDefs = props.Select(p =>
                    {
                        var colName = p.GetColumnName();
                        var t = Nullable.GetUnderlyingType(p.ClrType) ?? p.ClrType;
                        var isIntPk = pkCols.Count == 1 && pkCols.Contains(colName) && (t == typeof(int) || t == typeof(long));
                        if (isIntPk) return $"\"{colName}\" INTEGER PRIMARY KEY AUTOINCREMENT";
                        var isInt = t == typeof(int) || t == typeof(long) || t == typeof(bool) || t.IsEnum;
                        var sqlType = isInt ? "INTEGER" : "TEXT";
                        var pkClause = pkCols.Count == 1 && pkCols.Contains(colName) ? " PRIMARY KEY" : "";
                        var def = isInt ? "0" : (t == typeof(decimal) || t == typeof(double) ? "'0'" : "''");
                        var nullClause = p.IsNullable ? "" : $" NOT NULL DEFAULT {def}";
                        return $"\"{colName}\" {sqlType}{pkClause}{nullClause}";
                    });
                    using var cCmd = conn.CreateCommand();
                    cCmd.CommandText = $"CREATE TABLE IF NOT EXISTS \"{tableName}\" ({string.Join(", ", colDefs)})";
                    await cCmd.ExecuteNonQueryAsync();
                    existingTables.Add(tableName);
                    continue;
                }

                var existingCols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                using (var pCmd = conn.CreateCommand())
                {
                    pCmd.CommandText = $"PRAGMA table_info(\"{tableName}\")";
                    using var pr = await pCmd.ExecuteReaderAsync();
                    while (await pr.ReadAsync()) existingCols.Add(pr.GetString(1));
                }

                foreach (var p in props)
                {
                    var colName = p.GetColumnName();
                    if (existingCols.Contains(colName)) continue;
                    var t = Nullable.GetUnderlyingType(p.ClrType) ?? p.ClrType;
                    var isInt = t == typeof(int) || t == typeof(long) || t == typeof(bool) || t.IsEnum;
                    var sqlType = isInt ? "INTEGER" : "TEXT";
                    var def = isInt ? "0" : (t == typeof(decimal) || t == typeof(double) ? "'0'" : "''");
                    var nullPart = p.IsNullable ? "" : $" NOT NULL DEFAULT {def}";
                    using var aCmd = conn.CreateCommand();
                    aCmd.CommandText = $"ALTER TABLE \"{tableName}\" ADD COLUMN \"{colName}\" {sqlType}{nullPart}";
                    await aCmd.ExecuteNonQueryAsync();
                }
            }
        }
        finally
        {
            if (!wasOpen) conn.Close();
        }
    }

    private static async Task MigratePostgresAsync(AppDbContext db)
    {
        if (!db.Database.IsNpgsql()) return;
        var conn = db.Database.GetDbConnection();
        var wasOpen = conn.State == System.Data.ConnectionState.Open;
        if (!wasOpen) await conn.OpenAsync();
        try
        {
            using (var schemaCmd = conn.CreateCommand())
            {
                schemaCmd.CommandText = "CREATE SCHEMA IF NOT EXISTS minirec";
                await schemaCmd.ExecuteNonQueryAsync();
            }

            var existingTables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT table_name FROM information_schema.tables WHERE table_schema = 'minirec'";
                using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync()) existingTables.Add(r.GetString(0));
            }

            foreach (var et in db.Model.GetEntityTypes())
            {
                var tableName = et.GetTableName();
                if (string.IsNullOrWhiteSpace(tableName)) continue;
                var props = et.GetProperties().ToList();
                var pkCols = et.FindPrimaryKey()?.Properties.Select(p => p.GetColumnName()).ToHashSet(StringComparer.OrdinalIgnoreCase)
                    ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                if (!existingTables.Contains(tableName))
                {
                    var colDefs = props.Select(p =>
                    {
                        var colName = p.GetColumnName();
                        var t = Nullable.GetUnderlyingType(p.ClrType) ?? p.ClrType;
                        var isIntPk = pkCols.Count == 1 && pkCols.Contains(colName) && (t == typeof(int) || t == typeof(long));
                        if (isIntPk) return $"\"{colName}\" SERIAL PRIMARY KEY";
                        var sqlType = MapPgType(t);
                        var pkClause = pkCols.Count == 1 && pkCols.Contains(colName) ? " PRIMARY KEY" : "";
                        var nullClause = p.IsNullable ? "" : $" NOT NULL DEFAULT {DefaultPgValue(t)}";
                        return $"\"{colName}\" {sqlType}{pkClause}{nullClause}";
                    });
                    using var cCmd = conn.CreateCommand();
                    cCmd.CommandText = $"CREATE TABLE IF NOT EXISTS minirec.\"{tableName}\" ({string.Join(", ", colDefs)})";
                    await cCmd.ExecuteNonQueryAsync();
                    existingTables.Add(tableName);
                    continue;
                }

                var existingCols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                using (var cCmd = conn.CreateCommand())
                {
                    cCmd.CommandText = "SELECT column_name FROM information_schema.columns WHERE table_schema = 'minirec' AND table_name = @t";
                    var tp = cCmd.CreateParameter(); tp.ParameterName = "@t"; tp.Value = tableName; cCmd.Parameters.Add(tp);
                    using var cr = await cCmd.ExecuteReaderAsync();
                    while (await cr.ReadAsync()) existingCols.Add(cr.GetString(0));
                }

                foreach (var p in props)
                {
                    var colName = p.GetColumnName();
                    if (existingCols.Contains(colName)) continue;
                    var t = Nullable.GetUnderlyingType(p.ClrType) ?? p.ClrType;
                    var sqlType = MapPgType(t);
                    var nullPart = p.IsNullable ? "" : $" NOT NULL DEFAULT {DefaultPgValue(t)}";
                    using var aCmd = conn.CreateCommand();
                    aCmd.CommandText = $"ALTER TABLE minirec.\"{tableName}\" ADD COLUMN IF NOT EXISTS \"{colName}\" {sqlType}{nullPart}";
                    await aCmd.ExecuteNonQueryAsync();
                }
            }
        }
        catch (Exception ex) { Serilog.Log.Warning("MigratePostgresAsync skipped step: {Msg}", ex.Message); }
        finally { if (!wasOpen) conn.Close(); }
    }

    private static string MapPgType(Type t)
    {
        if (t == typeof(Guid)) return "uuid";
        if (t == typeof(int) || t.IsEnum) return "integer";
        if (t == typeof(long)) return "bigint";
        if (t == typeof(bool)) return "boolean";
        if (t == typeof(decimal)) return "numeric(18,2)";
        if (t == typeof(DateTime)) return "timestamp";
        return "text";
    }

    private static string DefaultPgValue(Type t)
    {
        if (t == typeof(Guid)) return $"'{TenantContext.DefaultOrgId}'";
        if (t == typeof(bool)) return "false";
        if (t == typeof(int) || t == typeof(long) || t == typeof(decimal) || t.IsEnum) return "0";
        if (t == typeof(DateTime)) return "now()";
        return "''";
    }
}
