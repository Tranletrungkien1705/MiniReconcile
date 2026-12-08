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

    private static async Task MigratePostgresAsync(AppDbContext db)
    {
        if (!db.Database.IsNpgsql()) return;
        var def = TenantContext.DefaultOrgId;
        var sql = new List<string>
        {
            "CREATE TABLE IF NOT EXISTS minirec.\"Orgs\" (\"Id\" uuid PRIMARY KEY, \"Code\" text NOT NULL DEFAULT 'HQ-HN', \"Name\" text NOT NULL DEFAULT '', \"TaxCode\" text NULL, \"Address\" text NULL, \"Phone\" text NULL, \"Email\" text NULL, \"AccountingStandard\" text NOT NULL DEFAULT 'TT200', \"DefaultCurrency\" text NOT NULL DEFAULT 'VND', \"LegalRepName\" text NULL, \"ApiKey\" text NOT NULL DEFAULT '', \"IsActive\" boolean NOT NULL DEFAULT true, \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_Orgs_ApiKey\" ON minirec.\"Orgs\" (\"ApiKey\")",
            "ALTER TABLE minirec.\"Orgs\" ADD COLUMN IF NOT EXISTS \"Code\" text NOT NULL DEFAULT 'HQ-HN'",
            "ALTER TABLE minirec.\"Orgs\" ADD COLUMN IF NOT EXISTS \"TaxCode\" text NULL",
            "ALTER TABLE minirec.\"Orgs\" ADD COLUMN IF NOT EXISTS \"Address\" text NULL",
            "ALTER TABLE minirec.\"Orgs\" ADD COLUMN IF NOT EXISTS \"Phone\" text NULL",
            "ALTER TABLE minirec.\"Orgs\" ADD COLUMN IF NOT EXISTS \"Email\" text NULL",
            "ALTER TABLE minirec.\"Orgs\" ADD COLUMN IF NOT EXISTS \"AccountingStandard\" text NOT NULL DEFAULT 'TT200'",
            "ALTER TABLE minirec.\"Orgs\" ADD COLUMN IF NOT EXISTS \"DefaultCurrency\" text NOT NULL DEFAULT 'VND'",
            "ALTER TABLE minirec.\"Orgs\" ADD COLUMN IF NOT EXISTS \"LegalRepName\" text NULL",
            "ALTER TABLE minirec.\"Orgs\" ADD COLUMN IF NOT EXISTS \"IsActive\" boolean NOT NULL DEFAULT true",

            $"ALTER TABLE minirec.\"Partners\" ADD COLUMN IF NOT EXISTS \"OrgId\" uuid NOT NULL DEFAULT '{def}'",
            "ALTER TABLE minirec.\"Partners\" ADD COLUMN IF NOT EXISTS \"PartnerType\" text NOT NULL DEFAULT 'Dealer'",
            "ALTER TABLE minirec.\"Partners\" ADD COLUMN IF NOT EXISTS \"Direction\" integer NOT NULL DEFAULT 0",
            "ALTER TABLE minirec.\"Partners\" ADD COLUMN IF NOT EXISTS \"TaxCode\" text NULL",
            "ALTER TABLE minirec.\"Partners\" ADD COLUMN IF NOT EXISTS \"Address\" text NULL",
            "ALTER TABLE minirec.\"Partners\" ADD COLUMN IF NOT EXISTS \"PaymentTermDays\" integer NOT NULL DEFAULT 30",
            "ALTER TABLE minirec.\"Partners\" ADD COLUMN IF NOT EXISTS \"CreditLimit\" numeric(18,2) NOT NULL DEFAULT 0",
            "ALTER TABLE minirec.\"Partners\" ADD COLUMN IF NOT EXISTS \"OpeningApBalance\" numeric(18,2) NOT NULL DEFAULT 0",
            "ALTER TABLE minirec.\"Partners\" ADD COLUMN IF NOT EXISTS \"OpeningApDueDate\" timestamp NULL",
            "ALTER TABLE minirec.\"Partners\" ADD COLUMN IF NOT EXISTS \"BankAccountNo\" text NULL",
            "ALTER TABLE minirec.\"Partners\" ADD COLUMN IF NOT EXISTS \"BankName\" text NULL",
            "ALTER TABLE minirec.\"Partners\" ADD COLUMN IF NOT EXISTS \"Status\" text NOT NULL DEFAULT 'Active'",
            "ALTER TABLE minirec.\"Partners\" ADD COLUMN IF NOT EXISTS \"UpdatedAt\" timestamp NOT NULL DEFAULT now()",

            $"ALTER TABLE minirec.\"Ledger\" ADD COLUMN IF NOT EXISTS \"OrgId\" uuid NOT NULL DEFAULT '{def}'",
            "ALTER TABLE minirec.\"Ledger\" ADD COLUMN IF NOT EXISTS \"Direction\" integer NOT NULL DEFAULT 0",
            "ALTER TABLE minirec.\"Ledger\" ADD COLUMN IF NOT EXISTS \"ChannelCode\" text NOT NULL DEFAULT 'ERP'",
            "ALTER TABLE minirec.\"Ledger\" ADD COLUMN IF NOT EXISTS \"MatchStatus\" integer NOT NULL DEFAULT 0",
            "ALTER TABLE minirec.\"Ledger\" ADD COLUMN IF NOT EXISTS \"MatchGroupCode\" text NULL",
            "ALTER TABLE minirec.\"Ledger\" ADD COLUMN IF NOT EXISTS \"ExternalRef\" text NULL",

            $"ALTER TABLE minirec.\"Statements\" ADD COLUMN IF NOT EXISTS \"OrgId\" uuid NOT NULL DEFAULT '{def}'",

            $"CREATE TABLE IF NOT EXISTS minirec.\"BankStatementLines\" (\"Id\" serial PRIMARY KEY, \"OrgId\" uuid NOT NULL DEFAULT '{def}', \"BankCode\" text NOT NULL DEFAULT 'VCB', \"AccountNumber\" text NOT NULL DEFAULT '', \"TransactionDate\" timestamp NOT NULL DEFAULT now(), \"ValueDate\" timestamp NOT NULL DEFAULT now(), \"BankRefNo\" text NOT NULL DEFAULT '', \"PartnerId\" integer NULL, \"PartnerCode\" text NULL, \"CounterpartyName\" text NULL, \"Description\" text NOT NULL DEFAULT '', \"TxDirection\" integer NOT NULL DEFAULT 0, \"Amount\" numeric(18,2) NOT NULL DEFAULT 0, \"ParsedDocNo\" text NULL, \"MatchStatus\" integer NOT NULL DEFAULT 0, \"MatchedGroupCode\" text NULL, \"MatchedLedgerEntryId\" integer NULL, \"MatchedCodLineId\" integer NULL, \"VarianceAmount\" numeric(18,2) NOT NULL DEFAULT 0, \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
            $"CREATE TABLE IF NOT EXISTS minirec.\"PlatformCodLines\" (\"Id\" serial PRIMARY KEY, \"OrgId\" uuid NOT NULL DEFAULT '{def}', \"SourceType\" text NOT NULL DEFAULT 'Marketplace', \"PlatformCode\" text NOT NULL DEFAULT 'SHOPEE', \"OrderCode\" text NOT NULL DEFAULT '', \"TrackingNo\" text NULL, \"PartnerId\" integer NULL, \"OrderDate\" timestamp NOT NULL DEFAULT now(), \"SettlementDate\" timestamp NOT NULL DEFAULT now(), \"GrossAmount\" numeric(18,2) NOT NULL DEFAULT 0, \"PlatformFee\" numeric(18,2) NOT NULL DEFAULT 0, \"TaxWithheld\" numeric(18,2) NOT NULL DEFAULT 0, \"NetPayoutAmount\" numeric(18,2) NOT NULL DEFAULT 0, \"BankRefNo\" text NULL, \"MatchStatus\" integer NOT NULL DEFAULT 0, \"MatchedGroupCode\" text NULL, \"MatchedBankLineId\" integer NULL, \"MatchedLedgerEntryId\" integer NULL, \"VarianceAmount\" numeric(18,2) NOT NULL DEFAULT 0, \"DiscrepancyReason\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
            $"CREATE TABLE IF NOT EXISTS minirec.\"MatchingToleranceRules\" (\"Id\" serial PRIMARY KEY, \"OrgId\" uuid NOT NULL DEFAULT '{def}', \"Code\" text NOT NULL DEFAULT '', \"Name\" text NOT NULL DEFAULT '', \"Scope\" text NOT NULL DEFAULT 'All', \"Priority\" integer NOT NULL DEFAULT 1, \"MaxAmountToleranceVnd\" numeric(18,2) NOT NULL DEFAULT 5000, \"MaxPctTolerance\" numeric(6,2) NOT NULL DEFAULT 0.5, \"DateWindowDays\" integer NOT NULL DEFAULT 3, \"AutoWriteOffFeeDiff\" boolean NOT NULL DEFAULT true, \"GlAccountCode\" text NOT NULL DEFAULT '6425', \"IsActive\" boolean NOT NULL DEFAULT true, \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
            $"CREATE TABLE IF NOT EXISTS minirec.\"DisputeTickets\" (\"Id\" serial PRIMARY KEY, \"OrgId\" uuid NOT NULL DEFAULT '{def}', \"TicketNo\" text NOT NULL DEFAULT '', \"Title\" text NOT NULL DEFAULT '', \"PartnerId\" integer NULL, \"PartnerCode\" text NULL, \"PartnerName\" text NULL, \"SourceChannel\" text NOT NULL DEFAULT 'Shopee', \"RefDocNo\" text NULL, \"StatementId\" integer NULL, \"BankLineId\" integer NULL, \"PlatformCodLineId\" integer NULL, \"LedgerEntryId\" integer NULL, \"MatchGroupCode\" text NULL, \"DiscrepancyAmount\" numeric(18,2) NOT NULL DEFAULT 0, \"ReasonCode\" text NOT NULL DEFAULT 'FEE_DIFF', \"Status\" integer NOT NULL DEFAULT 0, \"SlaDueAt\" timestamp NOT NULL DEFAULT now(), \"AssignedTo\" text NULL, \"WriteOffGlCode\" text NULL, \"ResolutionNote\" text NULL, \"ActivityLogJson\" text NOT NULL DEFAULT '[]', \"ResolvedAt\" timestamp NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now(), \"UpdatedAt\" timestamp NOT NULL DEFAULT now())"
        };

        foreach (var s in sql)
        {
            try { await db.Database.ExecuteSqlRawAsync(s); }
            catch (Exception ex) { Serilog.Log.Warning("MigratePostgresAsync skipped step: {Msg}", ex.Message); }
        }
    }
}
