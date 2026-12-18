using System;
using Verse;

namespace RimDigitalLife_RimPay
{
    // 单个 AI 供应商配置（照 RimTuber 的 AIProviderConfig 模式）
    public class RimPayProviderConfig : IExposable
    {
        public string label = "";
        public RimPayProvider provider = RimPayProvider.Player2;
        public string endpointUrl = "";
        public string apiKey = "";
        public string model = "";
        public bool enabled = false;

        public RimPayProviderConfig()
        {
        }

        public RimPayProviderConfig(RimPayProvider provider, string label = "", string endpointUrl = "", string apiKey = "", string model = "", bool enabled = true)
        {
            this.provider = provider;
            this.label = string.IsNullOrEmpty(label) ? provider.GetLabel() : label;
            this.endpointUrl = string.IsNullOrEmpty(endpointUrl) ? (provider.GetEndpointUrl() ?? "") : endpointUrl;
            this.apiKey = apiKey ?? "";
            this.model = string.IsNullOrEmpty(model) ? (provider.GetDefaultModel() ?? "") : model;
            this.enabled = enabled;
        }

        public string GetEffectiveEndpoint()
        {
            if (!string.IsNullOrEmpty(endpointUrl))
                return NormalizeEndpointUrl(endpointUrl);
            return NormalizeEndpointUrl(provider.GetEndpointUrl() ?? "");
        }

        // ============================================================
        // 端点规范化（404/405 修复，玩家可填端点的模组必带）
        //
        // 根因：玩家填本机网关时常只填域名或 /v1 目录，原样 POST 会撞
        // 404（本机网关找不到 URL）或 405（FastAPI 类中转站拒绝目录 POST）。
        // 实案：RimPay 自定义模式连本机 API 网关 404，RimTalk 正常，
        // 正因 RimTalk 侧自动补全了完整路径。
        //
        // 规则：
        // - 已含完整方法路径（/chat/completions、/completions、Claude
        //   /messages、Gemini /generateContent）→ 不动
        // - 版本目录（/v1、/v2、/v3、/v4、/v1beta、/openai、/api/paas 等）
        //   → 补 /chat/completions
        // - 只填域名 → 补 /v1/chat/completions
        // 仅请求时规范化，不回写玩家存储的配置原值。
        // ============================================================
        public static string NormalizeEndpointUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) return url;
            string u = url.Trim().TrimEnd('/');
            // 已填完整方法路径 → 不动
            if (u.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase) ||
                u.EndsWith("/completions", StringComparison.OrdinalIgnoreCase) ||
                u.EndsWith("/messages", StringComparison.OrdinalIgnoreCase) ||
                u.EndsWith("/generateContent", StringComparison.OrdinalIgnoreCase))
                return u;
            // 填了版本目录 → 补方法路径
            string[] knownVersionDirs = { "/v1", "/v2", "/v3", "/v4", "/v1beta", "/v1beta1", "/openai", "/api/paas", "/api/coding/paas" };
            foreach (string d in knownVersionDirs)
                if (u.EndsWith(d, StringComparison.OrdinalIgnoreCase))
                    return u + "/chat/completions";
            // 只填域名/未知网关根 → 标准 OpenAI 布局
            return u + "/v1/chat/completions";
        }

        public string GetEffectiveModel()
        {
            if (!string.IsNullOrEmpty(model))
                return model;
            return provider.GetDefaultModel() ?? "";
        }

        public string GetEffectiveKey()
        {
            return apiKey ?? "";
        }

        public string DisplayLabel
        {
            get
            {
                string pLabel = provider.GetLabel();
                string mLabel = GetEffectiveModel();
                if (!string.IsNullOrEmpty(mLabel) && mLabel != pLabel)
                    return $"{pLabel} ({mLabel})";
                return pLabel;
            }
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref label, "label", "");
            string pStr = provider.ToString();
            Scribe_Values.Look(ref pStr, "provider", "Player2");
            provider = RimPayProviderRegistry.FromString(pStr);
            Scribe_Values.Look(ref endpointUrl, "endpointUrl", "");
            Scribe_Values.Look(ref apiKey, "apiKey", "");
            Scribe_Values.Look(ref model, "model", "");
            Scribe_Values.Look(ref enabled, "enabled", false);
        }

        public RimPayProviderConfig Copy()
        {
            return new RimPayProviderConfig
            {
                label = label,
                provider = provider,
                endpointUrl = endpointUrl,
                apiKey = apiKey,
                model = model,
                enabled = enabled
            };
        }
    }
}