# Oracle SQL Parser HTTP Service

这是一个基于 ASP.NET Core 8.0 的 HTTP Web API 服务，用于解析 Oracle SQL 语句并返回语法错误信息。它封装了 `OracleVSSqlParser.dll` 的功能，提供 RESTful API 接口供外部应用（如 Java）调用。

## 项目结构

```
OracleSqlParserHttpService/
├── Program.cs                          # 主程序文件，包含HTTP API实现
├── OracleSqlParserHttpService.csproj   # 项目配置文件
├── OracleVSSqlParser.dll               # Oracle SQL解析器DLL
├── appsettings.json                    # 应用配置文件
├── appsettings.Development.json        # 开发环境配置
└── Properties/
    └── launchSettings.json             # 启动配置
```

## 核心代码说明

### Program.cs

主程序实现了以下功能：

1. **HTTP服务配置**
   - 监听端口：5000（HTTP）
   - 监听地址：0.0.0.0（所有网络接口）
   - 集成 Swagger UI 用于 API 文档和测试

2. **API端点**

   - `GET /api/health` - 健康检查
     - 返回服务状态信息

   - `POST /api/parseOracleSQL` - 解析SQL（推荐）
     - 接收JSON格式请求体：`{"sqlStatement": "SELECT * FROM users"}`
     - 返回JSON格式结果：`{"result": "OK"}` 或 `{"result": "错误信息"}`

   - `GET /api/parseOracleSQL?sql=<SQL语句>` - 解析SQL（便于测试）
     - 接收查询参数
     - 返回JSON格式结果

3. **核心方法 ParseOracleSQL**
   ```csharp
   static string ParseOracleSQL(string sqlStatement)
   {
       OracleLpParser parser = new OracleLpParser();
       var parseContext = parser.CheckStatements(sqlStatement, 12, null);

       if (parseContext?.ErrorInfo?.ErrorText != null &&
           !string.IsNullOrWhiteSpace(parseContext.ErrorInfo.ErrorText))
       {
           return parseContext.ErrorInfo.ErrorText;
       }

       return "OK";
   }
   ```

## 编译项目

### 前置条件
- .NET 8.0 SDK 或更高版本
- IDE: JetBrains Rider、Visual Studio 或 VS Code（可选）

### 编译命令

在项目目录下执行：

```bash
cd OracleSqlParserHttpService
dotnet build
```

编译成功后，输出目录为：
```
bin/Debug/net8.0/
├── OracleSqlParserHttpService           # 可执行文件（Linux/macOS）
├── OracleSqlParserHttpService.exe       # 可执行文件（Windows）
├── OracleSqlParserHttpService.dll       # 程序集
├── OracleVSSqlParser.dll                # Oracle解析器DLL
└── ... (其他依赖文件)
```

## 运行服务

### 开发模式运行

```bash
cd OracleSqlParserHttpService
dotnet run
```

服务启动后会显示：
```
Oracle SQL Parser HTTP Service starting...
Listening on http://0.0.0.0:5000
Swagger UI available at http://localhost:5000/swagger
```

### 生产环境运行

首先发布项目：

```bash
dotnet publish -c Release -o ./publish
```

然后运行发布的程序：

```bash
cd publish
./OracleSqlParserHttpService  # Linux/macOS
# 或
OracleSqlParserHttpService.exe  # Windows
```

## 发布自依赖,单文件,glibc
```bash
dotnet publish -c Release \
-r linux-x64 \
--self-contained true \
/p:PublishSingleFile=true \
-o ./publish-glibc
```

发布自依赖,单文件,musl静态依赖
```bash
dotnet publish -c Release \
  -r linux-x64-musl \
  --self-contained true \
  /p:PublishSingleFile=true \
  -o ./publish-musl

```




### 后台运行（Linux）

使用 systemd 或 nohup：

```bash
# 使用 nohup
nohup ./OracleSqlParserHttpService > service.log 2>&1 &

# 查看日志
tail -f service.log
```

## 测试服务

### 使用 curl 测试

1. **健康检查**
```bash
curl http://localhost:5000/api/health
# 返回: {"status":"healthy","service":"OracleSqlParserHttpService"}
```

2. **解析正确的SQL（POST）**
```bash
curl -X POST http://localhost:5000/api/parseOracleSQL \
  -H "Content-Type: application/json" \
  -d '{"sqlStatement": "SELECT * FROM users"}'
# 返回: {"result":"OK"}
```

3. **解析错误的SQL（POST）**
```bash
curl -X POST http://localhost:5000/api/parseOracleSQL \
  -H "Content-Type: application/json" \
  -d '{"sqlStatement": "SELEC * FROM users"}'
# 返回: {"result":"错误信息..."}
```

4. **解析SQL（GET，便于测试）**
```bash
curl "http://localhost:5000/api/parseOracleSQL?sql=SELECT%20*%20FROM%20users"
# 返回: {"result":"OK"}
```

### 使用 Swagger UI 测试

浏览器访问：`http://localhost:5000/swagger`

在 Swagger UI 界面可以：
- 查看所有API端点
- 在线测试API
- 查看请求/响应示例

## Java 调用示例

### 使用 Java HttpClient（Java 11+）

```java
import java.net.URI;
import java.net.http.HttpClient;
import java.net.http.HttpRequest;
import java.net.http.HttpResponse;
import com.google.gson.JsonObject;
import com.google.gson.JsonParser;

public class OracleSqlParserClient {
    private static final String API_URL = "http://localhost:5000/api/parseOracleSQL";
    private final HttpClient httpClient;

    public OracleSqlParserClient() {
        this.httpClient = HttpClient.newBuilder()
                .version(HttpClient.Version.HTTP_1_1)
                .build();
    }

    public String parseOracleSQL(String sqlStatement) throws Exception {
        // 构建JSON请求体
        JsonObject requestBody = new JsonObject();
        requestBody.addProperty("sqlStatement", sqlStatement);

        // 创建HTTP请求
        HttpRequest request = HttpRequest.newBuilder()
                .uri(URI.create(API_URL))
                .header("Content-Type", "application/json")
                .POST(HttpRequest.BodyPublishers.ofString(requestBody.toString()))
                .build();

        // 发送请求并获取响应
        HttpResponse<String> response = httpClient.send(request,
                HttpResponse.BodyHandlers.ofString());

        // 解析响应
        if (response.statusCode() == 200) {
            JsonObject jsonResponse = JsonParser.parseString(response.body())
                    .getAsJsonObject();
            return jsonResponse.get("result").getAsString();
        } else {
            throw new RuntimeException("HTTP Error: " + response.statusCode());
        }
    }

    public static void main(String[] args) {
        try {
            OracleSqlParserClient client = new OracleSqlParserClient();

            // 测试正确的SQL
            String result1 = client.parseOracleSQL("SELECT * FROM users");
            System.out.println("Result 1: " + result1);  // 输出: OK

            // 测试错误的SQL
            String result2 = client.parseOracleSQL("SELEC * FROM users");
            System.out.println("Result 2: " + result2);  // 输出: 错误信息

        } catch (Exception e) {
            e.printStackTrace();
        }
    }
}
```

**依赖（Maven）**：
```xml
<dependency>
    <groupId>com.google.code.gson</groupId>
    <artifactId>gson</artifactId>
    <version>2.10.1</version>
</dependency>
```

### 使用 Spring RestTemplate

```java
import org.springframework.http.*;
import org.springframework.web.client.RestTemplate;
import java.util.HashMap;
import java.util.Map;

public class OracleSqlParserClient {
    private static final String API_URL = "http://localhost:5000/api/parseOracleSQL";
    private final RestTemplate restTemplate;

    public OracleSqlParserClient() {
        this.restTemplate = new RestTemplate();
    }

    public String parseOracleSQL(String sqlStatement) {
        // 构建请求体
        Map<String, String> requestBody = new HashMap<>();
        requestBody.put("sqlStatement", sqlStatement);

        // 设置请求头
        HttpHeaders headers = new HttpHeaders();
        headers.setContentType(MediaType.APPLICATION_JSON);

        // 创建请求实体
        HttpEntity<Map<String, String>> entity = new HttpEntity<>(requestBody, headers);

        // 发送POST请求
        ResponseEntity<Map> response = restTemplate.exchange(
                API_URL,
                HttpMethod.POST,
                entity,
                Map.class
        );

        // 获取结果
        if (response.getStatusCode() == HttpStatus.OK) {
            return (String) response.getBody().get("result");
        } else {
            throw new RuntimeException("HTTP Error: " + response.getStatusCode());
        }
    }
}
```

### 使用 OkHttp

```java
import okhttp3.*;
import com.google.gson.JsonObject;
import com.google.gson.JsonParser;

public class OracleSqlParserClient {
    private static final String API_URL = "http://localhost:5000/api/parseOracleSQL";
    private static final MediaType JSON = MediaType.get("application/json; charset=utf-8");
    private final OkHttpClient httpClient;

    public OracleSqlParserClient() {
        this.httpClient = new OkHttpClient();
    }

    public String parseOracleSQL(String sqlStatement) throws Exception {
        // 构建JSON请求体
        JsonObject requestBody = new JsonObject();
        requestBody.addProperty("sqlStatement", sqlStatement);

        // 创建请求
        RequestBody body = RequestBody.create(requestBody.toString(), JSON);
        Request request = new Request.Builder()
                .url(API_URL)
                .post(body)
                .build();

        // 执行请求
        try (Response response = httpClient.newCall(request).execute()) {
            if (!response.isSuccessful()) {
                throw new RuntimeException("HTTP Error: " + response.code());
            }

            // 解析响应
            String responseBody = response.body().string();
            JsonObject jsonResponse = JsonParser.parseString(responseBody)
                    .getAsJsonObject();
            return jsonResponse.get("result").getAsString();
        }
    }
}
```

**依赖（Maven）**：
```xml
<dependency>
    <groupId>com.squareup.okhttp3</groupId>
    <artifactId>okhttp</artifactId>
    <version>4.12.0</version>
</dependency>
```

## 配置说明

### 修改监听端口

编辑 `appsettings.json` 或在 `Program.cs` 中修改：

```csharp
serverOptions.ListenAnyIP(5000); // 修改为其他端口
```

### 环境变量配置

可以通过环境变量覆盖配置：

```bash
export ASPNETCORE_URLS="http://0.0.0.0:8080"
dotnet run
```

## 与 Unix Socket 版本的区别

| 特性 | Unix Socket 版本 | HTTP 版本 |
|------|-----------------|-----------|
| 通信协议 | Unix Domain Socket | HTTP/REST |
| 端口 | 无（使用 `/tmp/oracle_parser.sock`） | 5000 |
| 跨主机访问 | 不支持 | 支持 |
| API 格式 | 纯文本（换行符分隔） | JSON |
| 文档 | 无 | Swagger UI |
| 测试便利性 | 需要专门客户端 | 浏览器、curl 即可测试 |
| Java 调用 | 需要 Unix Socket 库 | 标准 HTTP 客户端 |

## 故障排查

### 服务无法启动

1. 检查端口是否被占用：
```bash
netstat -tuln | grep 5000
# 或
lsof -i :5000
```

2. 修改为其他端口或停止占用端口的程序

### DLL 找不到

确保 `OracleVSSqlParser.dll` 在项目根目录，并且 `.csproj` 文件中配置了正确的引用。

### 跨域问题（CORS）

如果需要从浏览器调用，在 `Program.cs` 中添加 CORS 配置：

```csharp
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(builder =>
    {
        builder.AllowAnyOrigin()
               .AllowAnyMethod()
               .AllowAnyHeader();
    });
});

// ...

app.UseCors();
```

## 许可和版权

本项目仅用于封装 OracleVSSqlParser.dll，具体的解析功能和版权归 Oracle 所有。

## 联系方式

如有问题，请联系项目维护者。
