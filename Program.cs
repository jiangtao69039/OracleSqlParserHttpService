using OracleInternal.SqlAndPlsqlParser;

var builder = WebApplication.CreateBuilder(args);

// 配置Kestrel监听所有网络接口
builder.WebHost.ConfigureKestrel(serverOptions =>
{
    serverOptions.ListenAnyIP(16903);
});

var app = builder.Build();

// 健康检查endpoint
app.MapGet("/api/health", () =>
{
    return Results.Ok(new { status = "healthy", service = "OracleSqlParserHttpService" });
});

// parseOracleSQL API - POST方式接收JSON
app.MapPost("/api/parseOracleSQL", (SqlRequest request) =>
{
    try
    {
        if (string.IsNullOrWhiteSpace(request.SqlStatement))
        {
            return Results.Json(new ParseResponse { Code = 9999, Result = "" });
        }

        Console.WriteLine($"Received SQL: {request.SqlStatement}");

        var result = ParseOracleSQL(request.SqlStatement);

        Console.WriteLine($"Parse result: {result}");

        // 正常情况：code=10000
        // 如果result是"OK"表示解析成功，返回空字符串
        // 否则返回错误信息
        var response = new ParseResponse
        {
            Code = 10000,
            Result = result == "OK" ? "" : result
        };

        return Results.Json(response);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Error: {ex.Message}");
        // 异常情况：code=9999, result为空
        return Results.Json(new ParseResponse { Code = 9999, Result = "" });
    }
});


// 批量解析Oracle SQL - POST方式接收JSON数组
app.MapPost("/api/parseOracleSQLBatch", (BatchSqlRequest request) =>
{
    try
    {
        if (request?.Sqls == null || request.Sqls.Count == 0)
        {
            return Results.Json(new BatchParseResponse { Code = 9999, Result = new List<ParseResult>() });
        }

        Console.WriteLine($"Received batch SQL request with {request.Sqls.Count} statements");

        var results = new List<ParseResult>();
        int successCount = 0;

        // 处理每一个SQL语句
        foreach (var sqlItem in request.Sqls)
        {
            try
            {
                string parseResult;

                if (string.IsNullOrWhiteSpace(sqlItem.SqlStatement))
                {
                    parseResult = "SQL statement is empty";
                }
                else
                {
                    parseResult = ParseOracleSQL(sqlItem.SqlStatement);
                }

                // 如果解析成功（返回"OK"），info为空字符串
                var info = parseResult == "OK" ? "" : parseResult;

                if (parseResult == "OK")
                {
                    successCount++;
                }

                results.Add(new ParseResult
                {
                    Id = sqlItem.Id,
                    ErrorMessage = info
                });

                Console.WriteLine($"SQL ID {sqlItem.Id}: {(parseResult == "OK" ? "Success" : $"Failed - {parseResult}")}");
            }
            catch (Exception ex)
            {
                // 单个SQL处理异常
                results.Add(new ParseResult
                {
                    Id = sqlItem.Id,
                    ErrorMessage = $"Error: {ex.Message}"
                });
                Console.WriteLine($"SQL ID {sqlItem.Id}: Exception - {ex.Message}");
            }
        }

        // 如果全部失败，返回code=9999，result为空数组
        if (successCount == 0)
        {
            Console.WriteLine("All SQL statements failed");
            return Results.Json(new BatchParseResponse { Code = 9999, Result = results });
        }

        // 至少有一个成功，返回code=10000和所有结果
        Console.WriteLine($"Batch processing completed: {successCount}/{request.Sqls.Count} succeeded");
        return Results.Json(new BatchParseResponse { Code = 10000, Result = results });
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Batch processing error: {ex.Message}");
        return Results.Json(new BatchParseResponse { Code = 9999, Result = new List<ParseResult>() });
    }
});

Console.WriteLine("Oracle SQL Parser HTTP Service starting...");
Console.WriteLine("Listening on http://0.0.0.0:16903");

app.Run();

/// <summary>
/// 解析Oracle SQL语句并返回错误信息
/// </summary>
/// <param name="sqlStatement">要解析的SQL语句</param>
/// <returns>错误信息，如果没有错误则返回"OK"</returns>
static string ParseOracleSQL(string sqlStatement)
{
    try
    {
        // 调用OracleVSSqlParser.dll的getParseContext方法
        //var parseContext = ParserUtils.getParseContext(sqlStatement);
        OracleLpParser parser = new OracleLpParser();
        var parseContext = parser.CheckStatements(sqlStatement, 12, null);

        // 检查是否有错误信息
        if (parseContext?.ErrorInfo?.ErrorText != null && !string.IsNullOrWhiteSpace(parseContext.ErrorInfo.ErrorText))
        {
            return parseContext.ErrorInfo.ErrorText;
        }
        // 没有错误
        return "OK";
    }
    catch (Exception ex)
    {
        return $"Error: {ex.Message}";
    }
}

// 请求模型
record SqlRequest(string SqlStatement);

// 响应模型
record ParseResponse
{
    public int Code { get; set; }
    public string Result { get; set; } = "";
}

// 批量请求模型
record BatchSqlRequest
{
    public List<SqlItem> Sqls { get; set; } = new List<SqlItem>();
}

record SqlItem
{
    public int Id { get; set; }
    public string SqlStatement { get; set; } = "";
}

// 批量响应模型
record BatchParseResponse
{
    public int Code { get; set; }
    public List<ParseResult> Result { get; set; } = new List<ParseResult>();
}

record ParseResult
{
    public int Id { get; set; }
    public string ErrorMessage { get; set; } = "";
}
