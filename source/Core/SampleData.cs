namespace JsonFormatter.Core
{
    /// <summary>Made-up data for screenshots (WUH_SAMPLE). Nothing here is real.</summary>
    public static class SampleData
    {
        public const string Order =
            "{\"orderId\":\"ORD-10482\",\"placed\":\"2026-03-14T09:30:00Z\",\"customer\":{\"name\":\"Alex Example\",\"email\":\"alex@example.com\",\"vip\":false}," +
            "\"items\":[{\"sku\":\"MUG-001\",\"title\":\"Blue mug\",\"qty\":2,\"price\":8.50},{\"sku\":\"TEA-114\",\"title\":\"Green tea, 100 g\",\"qty\":1,\"price\":12}]," +
            "\"total\":29.00,\"currency\":\"EUR\",\"gift\":null,\"note\":\"Caf\\u00e9 delivery, please ring twice\"}";

        // The comma after "qty": 2 is a deliberate mistake.
        public const string Broken =
            "{\n  \"orderId\": \"ORD-10482\",\n  \"items\": [\n    { \"sku\": \"MUG-001\", \"qty\": 2, },\n    { \"sku\": \"TEA-114\", \"qty\": 1 }\n  ],\n  \"total\": 29.00\n}";
    }
}
