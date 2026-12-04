using System;
using System.Collections.Generic;

namespace BUSSINES.Models;

public partial class IdempotencyKey
{
    public string Key { get; set; } = null!;

    public string RequestPath { get; set; } = null!;

    public string RequestHash { get; set; } = null!;

    public int StatusCode { get; set; }

    public string ResponseBody { get; set; } = null!;

    public DateTime CreatedAtUtc { get; set; }

    public DateTime ExpiresAtUtc { get; set; }
}
