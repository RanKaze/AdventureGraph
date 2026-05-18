using System.Text.Json;
using WebApi.Models;
using OpenAI;

namespace WebApi.Services
{
    public class ToolService
    {
        private readonly ILogger<ToolService> _logger;

        public ToolService(ILogger<ToolService> logger)
        {
            _logger = logger;
        }

        public string ResolvePath(string folder, string fileName)
        {
            var sep = folder.EndsWith("/") || folder.EndsWith("\\") ? "" : "/";
            if (fileName.StartsWith("/") || fileName.StartsWith("\\"))
                fileName = fileName.Substring(1);
            return $"{folder}{sep}{fileName}";
        }

        public async Task<string> ExecuteListFiles(string folder, string subPath)
        {
            try
            {
                var target = string.IsNullOrEmpty(subPath) ? folder : ResolvePath(folder, subPath);
                if (!Directory.Exists(target))
                    return JsonSerializer.Serialize(new { error = "Directory not found" });

                var files = Directory.GetFiles(target).Select(f => Path.GetFileName(f)).ToList();
                var dirs = Directory.GetDirectories(target).Select(d => Path.GetFileName(d) + "/").ToList();
                dirs.AddRange(files);
                return JsonSerializer.Serialize(dirs);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to list files in {Path}", folder);
                return JsonSerializer.Serialize(new { error = ex.Message });
            }
        }

        public async Task<string> ExecuteReadFile(string folder, string filePath)
        {
            try
            {
                var fullPath = ResolvePath(folder, filePath);
                if (!File.Exists(fullPath))
                    return "File not found";

                var content = await File.ReadAllTextAsync(fullPath);
                return content;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to read file {Path}", filePath);
                return $"Error: {ex.Message}";
            }
        }

        public async Task<string> ExecuteWriteFile(string folder, string filePath, string content)
        {
            try
            {
                var fullPath = ResolvePath(folder, filePath);
                var dir = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                await File.WriteAllTextAsync(fullPath, content);
                return JsonSerializer.Serialize(new { status = "written", path = filePath, content });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to write file {Path}", filePath);
                return $"Error: {ex.Message}";
            }
        }

        public List<object> GetToolSchemas()
        {
            return new List<object>
            {
                new
                {
                    type = "function",
                    function = new
                    {
                        name = "list_files",
                        description = "List all files in the project folder. Use this to explore the project structure.",
                        parameters = new
                        {
                            type = "object",
                            properties = new
                            {
                                path = new
                                {
                                    type = "string",
                                    description = "Subdirectory relative to project folder. Leave empty for root."
                                }
                            },
                            required = new string[] { }
                        }
                    }
                },
                new
                {
                    type = "function",
                    function = new
                    {
                        name = "read_file",
                        description = "Read a file's content. Returns the file content or null if not found.",
                        parameters = new
                        {
                            type = "object",
                            properties = new
                            {
                                path = new
                                {
                                    type = "string",
                                    description = "File path relative to the project folder, e.g. 'src/main.ts'"
                                }
                            },
                            required = new[] { "path" }
                        }
                    }
                },
                new
                {
                    type = "function",
                    function = new
                    {
                        name = "write_file",
                        description = "Write content to a file. Creates the file and any necessary parent directories. Overwrites if exists.",
                        parameters = new
                        {
                            type = "object",
                            properties = new
                            {
                                path = new
                                {
                                    type = "string",
                                    description = "File path relative to the project folder, e.g. 'src/main.ts'"
                                },
                                content = new
                                {
                                    type = "string",
                                    description = "The content to write to the file"
                                }
                            },
                            required = new[] { "path", "content" }
                        }
                    }
                },
                new
                {
                    type = "function",
                    function = new
                    {
                        name = "present_options",
                        description = "Present a list of options for the user to choose from. Use this when you need the user to make a selection between multiple choices.",
                        parameters = new
                        {
                            type = "object",
                            properties = new
                            {
                                question = new
                                {
                                    type = "string",
                                    description = "The question or prompt to show the user"
                                },
                                options = new
                                {
                                    type = "array",
                                    items = new { type = "string" },
                                    description = "List of options for the user to choose from"
                                }
                            },
                            required = new[] { "question", "options" }
                        }
                    }
                },
                new
                {
                    type = "function",
                    function = new
                    {
                        name = "wait_for_selection",
                        description = "Wait for the user to make a selection from previously presented options. Call this AFTER present_options to get the user's choice.",
                        parameters = new
                        {
                            type = "object",
                            properties = new Dictionary<string, object>(),
                            required = new string[] { }
                        }
                    }
                },
                new
                {
                    type = "function",
                    function = new
                    {
                        name = "set_ai_name",
                        description = "Set or change the AI assistant's display name. Use when the user asks what your name is or wants to give you a name.",
                        parameters = new
                        {
                            type = "object",
                            properties = new
                            {
                                name = new
                                {
                                    type = "string",
                                    description = "The new name for the AI assistant"
                                }
                            },
                            required = new[] { "name" }
                        }
                    }
                },
                new
                {
                    type = "function",
                    function = new
                    {
                        name = "finish_conversation",
                        description = "Call this to finalize your response and end the conversation. You MUST call this when you have completed all file operations and are ready to present your final answer to the user. Do NOT use this if you still need to perform any tool calls.",
                        parameters = new
                        {
                            type = "object",
                            properties = new
                            {
                                summary = new
                                {
                                    type = "string",
                                    description = "A brief summary of what was accomplished in this conversation."
                                }
                            },
                            required = new[] { "summary" }
                        }
                    }
                }
            };
        }

        [CLSCompliant(false)]
        public ICollection<Tool> GetOpenAiToolSchemas()
        {
            return new List<Tool>
            {
                new Tool(
                    new Function(
                        name: "list_files",
                        description: "List all files in the project folder. Use this to explore the project structure.",
                        parameters: JsonSerializer.SerializeToNode(new
                        {
                            type = "object",
                            properties = new
                            {
                                path = new
                                {
                                    type = "string",
                                    description = "Subdirectory relative to project folder. Leave empty for root."
                                }
                            },
                            required = new string[] { }
                        })
                    )
                ),
                new Tool(
                    new Function(
                        name: "read_file",
                        description: "Read a file's content. Returns the file content or null if not found.",
                        parameters: JsonSerializer.SerializeToNode(new
                        {
                            type = "object",
                            properties = new
                            {
                                path = new
                                {
                                    type = "string",
                                    description = "File path relative to the project folder, e.g. 'src/main.ts'"
                                }
                            },
                            required = new[] { "path" }
                        })
                    )
                ),
                new Tool(
                    new Function(
                        name: "write_file",
                        description: "Write content to a file. Creates the file and any necessary parent directories. Overwrites if exists.",
                        parameters: JsonSerializer.SerializeToNode(new
                        {
                            type = "object",
                            properties = new
                            {
                                path = new
                                {
                                    type = "string",
                                    description = "File path relative to the project folder, e.g. 'src/main.ts'"
                                },
                                content = new
                                {
                                    type = "string",
                                    description = "The content to write to the file"
                                }
                            },
                            required = new[] { "path", "content" }
                        })
                    )
                ),
                new Tool(
                    new Function(
                        name: "finish_conversation",
                        description: "Call this to finalize your response and end the conversation. You MUST call this when you have completed all file operations and are ready to present your final answer to the user. Do NOT use this if you still need to perform any tool calls.",
                        parameters: JsonSerializer.SerializeToNode(new
                        {
                            type = "object",
                            properties = new
                            {
                                summary = new
                                {
                                    type = "string",
                                    description = "A brief summary of what was accomplished in this conversation."
                                }
                            },
                            required = new[] { "summary" }
                        })
                    )
                ),
            };
        }

        [CLSCompliant(false)]
        public IReadOnlyDictionary<string, Func<string, CancellationToken, Task<string>>> GetToolCalls(string projectFolder)
        {
            return new Dictionary<string, Func<string, CancellationToken, Task<string>>>
            {
                ["list_files"] = async (args, _) => await ExecuteListFiles(projectFolder, ""),
                ["read_file"] = async (args, _) =>
                {
                    var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(args);
                    var path = dict?.GetValueOrDefault("path") ?? "";
                    return await ExecuteReadFile(projectFolder, path);
                },
                ["write_file"] = async (args, _) =>
                {
                    var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(args);
                    var path = dict?.GetValueOrDefault("path") ?? "";
                    var content = dict?.GetValueOrDefault("content") ?? "";
                    return await ExecuteWriteFile(projectFolder, path, content);
                },
                ["finish_conversation"] = async (args, _) => "ok",
            };
        }
    }
}
