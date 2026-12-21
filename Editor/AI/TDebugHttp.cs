using System;
using System.IO;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace TDebug.Editor
{
    /// <summary>本机 HTTP 路由和无会话的 MCP JSON 响应。</summary>
    internal static class TDebugHttp
    {
        /// <summary>使用初始化握手的协议版本。</summary>
        private const string Legacy = "2025-11-25";
        /// <summary>逐请求协商的协议版本。</summary>
        private const string Modern = "2026-07-28";
        /// <summary>Skill 资源标识。</summary>
        private const string SkillUri = "tdebug://skill";
        /// <summary>统一响应上限，单位为字节。</summary>
        private const int MaxBytes = 128 * 1024;

        /// <summary>写回紧凑 JSON 或 Skill 文本。</summary>
        private static async Task Send(HttpListenerResponse response, int status, object data)
        {
            bool markdown = data is string;
            string body = markdown ? (string)data : JsonConvert.SerializeObject(data, Formatting.None);
            byte[] bytes = Encoding.UTF8.GetBytes(body);
            if (bytes.Length > MaxBytes)
                throw new TDebugFault("TOO_LARGE", "请缩小返回范围", 413);
            response.StatusCode = status;
            response.ContentType = markdown ? "text/markdown; charset=utf-8" : "application/json; charset=utf-8";
            response.ContentLength64 = bytes.Length;
            await response.OutputStream.WriteAsync(bytes, 0, bytes.Length);
        }

        /// <summary>读取有限长度的 JSON，拒绝重复字段和非对象请求。</summary>
        private static async Task<JObject> Body(HttpListenerRequest request)
        {
            string contentType = request.ContentType?.Split(';')[0];
            if (!string.Equals(contentType?.Trim(), "application/json", StringComparison.OrdinalIgnoreCase))
                throw new TDebugFault("CONTENT_TYPE", "请发送 application/json", 415);
            if (request.ContentLength64 < 0)
                throw new TDebugFault("LENGTH_REQUIRED", "请提供 Content-Length", 411);
            if (request.ContentLength64 > 32768)
                throw new TDebugFault("TOO_LARGE", "请求最多 32 KiB", 413);
            var buffer = new byte[request.ContentLength64];
            int offset = 0;
            Task timeout = Task.Delay(5000);
            while (offset < buffer.Length)
            {
                Task<int> read = request.InputStream.ReadAsync(buffer, offset, buffer.Length - offset);
                if (await Task.WhenAny(read, timeout) == timeout)
                    throw new TDebugFault("TIMEOUT", "读取请求超时", 408);
                int size = await read;
                if (size == 0)
                    throw new JsonException();
                offset += size;
            }

            using var input = new StringReader(Encoding.UTF8.GetString(buffer));
            using var reader = new JsonTextReader(input) { DateParseHandling = DateParseHandling.None, MaxDepth = 16 };
            JObject body = JObject.Load(reader, new JsonLoadSettings
            {
                DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
            });
            if (reader.Read())
                throw new JsonException();
            return body;
        }

        /// <summary>对所有路由校验目标主机、浏览器来源和可选凭据。</summary>
        internal static async Task Handle(TDebugServer server, HttpListenerContext context)
        {
            HttpListenerRequest request = context.Request;
            HttpListenerResponse response = context.Response;
            response.Headers["Cache-Control"] = "no-store";
            response.Headers["X-Content-Type-Options"] = "nosniff";
            string path = request.Url.AbsolutePath;
            try
            {
                string origin = request.Headers["Origin"];
                if (request.Headers["Host"] != "127.0.0.1:" + TDebugServer.Port)
                    throw new TDebugFault("INVALID_HOST", "仅允许本机地址", 403);
                if (origin != null && origin != TDebugServer.Url.TrimEnd('/'))
                    throw new TDebugFault("INVALID_ORIGIN", "拒绝该来源", 403);
                if (server.Token != null && request.Headers["Authorization"] != "Bearer " + server.Token)
                {
                    response.Headers["WWW-Authenticate"] = "Bearer";
                    throw new TDebugFault("UNAUTHORIZED", "请在 TDebug 复制令牌并发送 Authorization: Bearer <token>", 401);
                }

                if (request.HttpMethod == "GET")
                {
                    if (path == "/")
                    {
                        await Send(response, 200, TDebugTools.Skill());
                        return;
                    }
                    if (path == "/health")
                    {
                        await Send(response, 200, new
                        {
                            service = "TDebug", version = "1.0", project = TDebugServer.Project,
                            projectId = TDebugServer.ProjectId, instanceId = TDebugServer.Instance,
                            control = TDebugServer.Control, ready = true, mcp = TDebugServer.Url + "mcp"
                        });
                        return;
                    }
                    if (path == "/skills")
                    {
                        await Send(response, 200, new
                        {
                            tools = TDebugTools.Definitions, control = TDebugServer.Control,
                            examples = TDebugTools.Examples()
                        });
                        return;
                    }
                }
                if (request.HttpMethod != "POST")
                {
                    response.Headers["Allow"] = "POST";
                    throw new TDebugFault("METHOD", "请使用 POST", 405);
                }
                JObject body = await Body(request);
                if (path == "/mcp")
                {
                    await Rpc(server, request, response, body);
                    return;
                }
                if (!path.StartsWith("/skill/", StringComparison.Ordinal))
                    throw new TDebugFault("NOT_FOUND", "请访问根链接", 404);
                JObject data = await server.Call(path.Substring(7), body);
                await Send(response, 200, new { ok = true, data });
            }
            catch (TDebugFault error)
            {
                await Send(response, error.Status, new { ok = false, error = Failure(error) });
            }
            catch (JsonException)
            {
                if (path == "/mcp")
                    await RpcError(response, null, -32700, "Parse error");
                else
                    await Send(response, 400, new { ok = false, error = "INVALID_JSON" });
            }
            catch (Exception)
            {
                if (path == "/mcp")
                    await RpcError(response, null, -32603, "Internal error");
                else
                    await Send(response, 500, new { ok = false, error = "INTERNAL_ERROR" });
            }
        }

        /// <summary>只返回公开的错误信息。</summary>
        private static object Failure(TDebugFault error) => new { code = error.Code, message = error.Message };

        /// <summary>生成 JSON-RPC 错误信封。</summary>
        private static Task RpcError(HttpListenerResponse response, JToken id, int code, string message,
            int status = 400, object data = null)
        {
            return Send(response, status, new { jsonrpc = "2.0", id, error = new { code, message, data } });
        }

        /// <summary>识别协议版本，并在分发前检查镜像请求头。</summary>
        private static async Task Rpc(TDebugServer server, HttpListenerRequest request,
            HttpListenerResponse response, JObject body)
        {
            JToken id = body["id"];
            // 拒绝无效信封，禁止通知或非法参数触发控制。
            if (body["jsonrpc"]?.Type != JTokenType.String || (string)body["jsonrpc"] != "2.0"
                || body["method"]?.Type != JTokenType.String
                || body["params"] is not (null or JObject) || id?.Type is not (null or JTokenType.Integer or JTokenType.String))
            {
                await RpcError(response, null, -32600, "Invalid request");
                return;
            }
            string method = (string)body["method"];
            if (id == null)
            {
                response.StatusCode = 202;
                response.ContentLength64 = 0;
                return;
            }
            var args = body["params"] as JObject ?? new JObject();
            var meta = args["_meta"] as JObject;
            string version = request.Headers["MCP-Protocol-Version"];
            string declared = (string)meta?["io.modelcontextprotocol/protocolVersion"];
            bool modern = declared != null || version == Modern || method == "server/discover";
            string[] supported = { Modern, Legacy };
            // 兼容初始化阶段未携带协议头的旧客户端，其他显式未知版本拒绝执行。
            if (version != null && version != Modern && version != Legacy && method != "initialize")
            {
                await RpcError(response, id, -32022, "Unsupported protocol version", 400,
                    new { supported, requested = version });
                return;
            }
            if (modern)
            {
                string expected = method == "tools/call" ? (string)args["name"] : null;
                if (method == "resources/read")
                    expected = (string)args["uri"];
                // 新协议在 HTTP 头和正文中同时声明版本、方法和资源名，必须完全一致。
                if (version != Modern || declared != version || request.Headers["Mcp-Method"] != method
                    || request.Headers["Mcp-Name"] != expected)
                {
                    await RpcError(response, id, -32020, "Header mismatch");
                    return;
                }
                if (meta?["io.modelcontextprotocol/clientInfo"] is not JObject
                    || meta["io.modelcontextprotocol/clientCapabilities"] is not JObject)
                {
                    await RpcError(response, id, -32602, "Missing client metadata");
                    return;
                }
            }
            var info = new { name = "tdebug", version = "1.0" };
            var capabilities = new { tools = new { }, resources = new { } };
            const string instructions = "先调用 tdebug_get_skill，确认项目后再查询或控制。";
            object result;
            switch (method)
            {
                case "initialize" when !modern:
                    result = new { protocolVersion = Legacy, capabilities, serverInfo = info, instructions };
                    break;
                case "server/discover":
                    result = new
                    {
                        supportedVersions = supported, capabilities, instructions,
                        _meta = new JObject { ["io.modelcontextprotocol/serverInfo"] = JObject.FromObject(info) }
                    };
                    break;
                case "ping":
                    result = new { };
                    break;
                case "tools/list":
                    result = new { tools = TDebugTools.Definitions };
                    break;
                case "resources/list":
                    result = new { resources = new[] { new { uri = SkillUri, name = "TDebug Skill", mimeType = "text/markdown" } } };
                    break;
                case "resources/templates/list":
                    result = new { resourceTemplates = Array.Empty<object>() };
                    break;
                case "resources/read":
                    if ((string)args["uri"] != SkillUri)
                    {
                        await RpcError(response, id, -32002, "Resource not found", 200);
                        return;
                    }
                    result = new { contents = new[] { new { uri = SkillUri, mimeType = "text/markdown", text = TDebugTools.Skill() } } };
                    break;
                case "tools/call":
                    if (args["name"]?.Type != JTokenType.String || args["arguments"] is not (null or JObject))
                    {
                        await RpcError(response, id, -32602, "Invalid tool arguments");
                        return;
                    }
                    string name = (string)args["name"];
                    try
                    {
                        JObject data = await server.Call(name, args["arguments"] as JObject ?? new JObject());
                        string text = (string)data["skill"] ?? data.ToString(Formatting.None);
                        if (Encoding.UTF8.GetByteCount(text) > 42000)
                            text = "完整结果见 structuredContent";
                        result = new { structuredContent = data, content = new[] { new { type = "text", text } }, isError = false };
                    }
                    catch (TDebugFault error)
                    {
                        if (error.Code == "UNKNOWN_TOOL")
                        {
                            await RpcError(response, id, -32602, error.Message, 200);
                            return;
                        }
                        string text = error.Code + " " + error.Message;
                        result = new { isError = true, content = new[] { new { type = "text", text } } };
                    }
                    break;
                default:
                    await RpcError(response, id, -32601, "Method not found", modern ? 404 : 200);
                    return;
            }
            await Send(response, 200, new { jsonrpc = "2.0", id, result });
        }
    }
}
