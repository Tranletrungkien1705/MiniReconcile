using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using Xunit;

namespace MiniReconcile.Tests;

public sealed class CopilotAndConsentTests
{
    [Fact]
    public async Task ConsentEndpoints_EnforceTier1Validation_AndPersistToDatabase()
    {
        await using var host = await ReconcileApiHost.StartAsync();
        using var http = new HttpClient { BaseAddress = host.BaseAddress };

        var policyResp = await http.GetAsync("/api/v1/consent/policy");
        Assert.Equal(HttpStatusCode.OK, policyResp.StatusCode);
        var policy = await policyResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("2026.1", policy.GetProperty("policyVersion").GetString());

        var rejectResp = await http.PostAsJsonAsync("/api/v1/consent/accept", new
        {
            userId = "rec-01",
            email = "doisoat@minireconcile.vn",
            fullName = "Phạm Đối Soát",
            role = "ArApAccountant",
            systemCode = "MiniReconcile",
            consentProfileAndLogin = false,
            consentPreferencesAndAiHistory = true,
            policyVersion = "2026.1"
        });
        Assert.Equal(HttpStatusCode.BadRequest, rejectResp.StatusCode);

        var okResp = await http.PostAsJsonAsync("/api/v1/consent/accept", new
        {
            userId = "rec-01",
            email = "doisoat@minireconcile.vn",
            fullName = "Phạm Đối Soát",
            phone = "0904848202",
            role = "ArApAccountant",
            systemCode = "MiniReconcile",
            consentProfileAndLogin = true,
            consentPreferencesAndAiHistory = true,
            policyVersion = "2026.1"
        });
        Assert.Equal(HttpStatusCode.OK, okResp.StatusCode);

        var latestResp = await http.GetAsync("/api/v1/consent/me?userId=rec-01");
        Assert.Equal(HttpStatusCode.OK, latestResp.StatusCode);
        var latest = await latestResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(latest.GetProperty("hasAcceptedTier1").GetBoolean());
        Assert.True(latest.GetProperty("latestRecord").GetProperty("consentProfileAndLogin").GetBoolean());

        // Anonymous business API MUST be blocked with 401
        var anonSummary = await http.GetAsync("/api/summary");
        Assert.Equal(HttpStatusCode.Unauthorized, anonSummary.StatusCode);
    }

    [Fact]
    public async Task ReconcileCopilot_ExecutesRealDbTools_ConfirmCard_AndEnforcesRbac()
    {
        await using var host = await ReconcileApiHost.StartAsync();
        using var http = new HttpClient { BaseAddress = host.BaseAddress };

        var metaResp = await http.GetAsync("/api/v1/copilot/meta");
        Assert.Equal(HttpStatusCode.OK, metaResp.StatusCode);
        var meta = await metaResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ReconcileCopilot", meta.GetProperty("persona").GetProperty("botName").GetString());
        Assert.True(meta.GetProperty("allowedTools").GetArrayLength() >= 4);

        // Read 1: get_aging_overdue_summary
        var agingResp = await http.PostAsJsonAsync("/api/v1/copilot/chat", new
        {
            message = "Tổng hợp tuổi nợ AR/AP quá hạn và dự phòng TT48"
        });
        Assert.Equal(HttpStatusCode.OK, agingResp.StatusCode);
        var agingJson = await agingResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("get_aging_overdue_summary", agingJson.GetProperty("toolExecuted").GetString());

        // Read 2: list_open_disputes
        var dispResp = await http.PostAsJsonAsync("/api/v1/copilot/chat", new
        {
            message = "Danh sách tranh chấp và sai lệch đang mở"
        });
        Assert.Equal(HttpStatusCode.OK, dispResp.StatusCode);
        var dispJson = await dispResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("list_open_disputes", dispJson.GetProperty("toolExecuted").GetString());

        // Read 3: check_partner_credit_limit
        var credResp = await http.PostAsJsonAsync("/api/v1/copilot/chat", new
        {
            message = "Kiểm tra hạn mức tín dụng đối tác"
        });
        Assert.Equal(HttpStatusCode.OK, credResp.StatusCode);
        var credJson = await credResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("check_partner_credit_limit", credJson.GetProperty("toolExecuted").GetString());

        // Mutation: run_three_way_match_job -> MUST pause for Confirm Card
        var runResp = await http.PostAsJsonAsync("/api/v1/copilot/chat", new
        {
            message = "Chạy đối soát 3 chiều tự động ngay"
        });
        Assert.Equal(HttpStatusCode.OK, runResp.StatusCode);
        var runJson = await runResp.Content.ReadFromJsonAsync<JsonElement>();
        var pendingAction = runJson.GetProperty("pendingAction");
        Assert.Equal("run_three_way_match_job", pendingAction.GetProperty("toolName").GetString());
        Assert.Equal("Pending", pendingAction.GetProperty("status").GetString());
        var actionId = pendingAction.GetProperty("actionId").GetString()!;

        var confirmResp = await http.PostAsync($"/api/v1/copilot/confirm/{actionId}", null);
        Assert.Equal(HttpStatusCode.OK, confirmResp.StatusCode);
        var confirmJson = await confirmResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(string.IsNullOrWhiteSpace(confirmJson.GetProperty("entityCode").GetString()));

        // RBAC enforcement: Guest role denied with 401 Unauthorized
        using var rbacReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/copilot/chat")
        {
            Content = JsonContent.Create(new { message = "Chạy đối soát 3 chiều tự động ngay" })
        };
        rbacReq.Headers.Add("X-Copilot-Role", "Guest");
        var rbacResp = await http.SendAsync(rbacReq);
        Assert.Equal(HttpStatusCode.Unauthorized, rbacResp.StatusCode);
        var rbacJson = await rbacResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(rbacJson.GetProperty("blockedByRbac").GetBoolean());
    }

    private sealed class ReconcileApiHost : IAsyncDisposable
    {
        private readonly Process _process;
        private readonly string _dbPath;
        public Uri BaseAddress { get; }

        private ReconcileApiHost(Process process, string dbPath, Uri baseAddress)
        {
            _process = process;
            _dbPath = dbPath;
            BaseAddress = baseAddress;
        }

        public static async Task<ReconcileApiHost> StartAsync()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();

            var dbPath = Path.Combine(Path.GetTempPath(), $"minirec_copilot_test_{Guid.NewGuid():N}.db");
            var apiDll = typeof(MiniReconcile.Data.AppDbContext).Assembly.Location;
            var apiDir = Path.GetDirectoryName(apiDll)!;

            var psi = new ProcessStartInfo("dotnet", $"\"{apiDll}\"")
            {
                WorkingDirectory = apiDir,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            psi.Environment["PORT"] = port.ToString();
            psi.Environment["CONNECTION_STRING"] = $"Data Source={dbPath}";
            psi.Environment["REDIS_URL"] = "";

            var proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start MiniReconcile host");
            var baseUri = new Uri($"http://127.0.0.1:{port}");
            var host = new ReconcileApiHost(proc, dbPath, baseUri);

            using var probe = new HttpClient { BaseAddress = baseUri, Timeout = TimeSpan.FromSeconds(2) };
            for (var i = 0; i < 60; i++)
            {
                if (proc.HasExited)
                {
                    var err = await proc.StandardError.ReadToEndAsync();
                    throw new InvalidOperationException($"MiniReconcile exited ({proc.ExitCode}): {err}");
                }
                try
                {
                    var r = await probe.GetAsync("/healthz");
                    if (r.IsSuccessStatusCode) return host;
                }
                catch { }
                await Task.Delay(250);
            }

            await host.DisposeAsync();
            throw new TimeoutException("Timed out waiting for MiniReconcile /healthz");
        }

        public async ValueTask DisposeAsync()
        {
            try { if (!_process.HasExited) _process.Kill(entireProcessTree: true); } catch { }
            _process.Dispose();
            foreach (var ext in new[] { "", "-shm", "-wal" })
            {
                try { File.Delete(_dbPath + ext); } catch { }
            }
        }
    }
}
