using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace PhoneBox.Agent;

/// <summary>IA do painel. As chaves ficam em keys.env, ao lado do .exe, e nunca saem do PC.</summary>
public static class AiChat
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(85) };

    public static async Task<IResult> Ask(string? p, string? q, CancellationToken ct)
    {
        var file = Path.Combine(Path.GetDirectoryName(Environment.ProcessPath) ?? ".", "keys.env");
        if (!File.Exists(file)) return Text("Falta o arquivo keys.env ao lado do PhoneBoxAgent.exe no PC.");
        var env = File.ReadAllLines(file).Select(l => l.Split('=', 2)).Where(a => a.Length == 2)
            .ToDictionary(a => a[0].Trim(), a => a[1].Trim());
        if (string.IsNullOrWhiteSpace(q) || q.Length > 1500) return Text("Pergunta vazia ou longa demais.");
        var nv = p == "nvidia";
        var pre = nv ? "NVIDIA" : "GOOGLE";
        if (!env.TryGetValue(pre + "_KEY", out var key) || !env.TryGetValue(pre + "_MODEL", out var model))
            return Text("keys.env incompleto.");
        var url = nv ? "https://integrate.api.nvidia.com/v1/chat/completions"
            : "https://generativelanguage.googleapis.com/v1beta/openai/chat/completions";
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = JsonContent.Create(new { model, messages = new[] { new { role = "user", content = q } } })
            };
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
            using var res = await Http.SendAsync(req, ct);
            if (!res.IsSuccessStatusCode) return Text($"Erro da API: {(int)res.StatusCode}");
            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
            return Text(doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? "");
        }
        catch (Exception e)
        {
            return Text("Falha: " + e.GetType().Name);
        }
    }

    private static IResult Text(string text) => Results.Json(new { text });
}
