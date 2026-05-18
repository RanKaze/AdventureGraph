using System.Runtime.InteropServices;
using Microsoft.AspNetCore.Mvc;
using WebApi.Services;

namespace WebApi.Controllers
{
    [ApiController]
    [Route("/api/files")]
    public class FilesController : ControllerBase
    {
        private readonly ToolService _toolService;

        public FilesController(ToolService toolService)
        {
            _toolService = toolService;
        }

        /* --------------------------------------------------------------- */
        /*  Win32 P/Invoke – force dialog to top-most / foreground         */
        /* --------------------------------------------------------------- */

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, IntPtr lpdwProcessId);

        [DllImport("user32.dll")]
        private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_SHOWWINDOW = 0x0040;
        private const int SW_SHOW = 5;

        /// <summary>
        /// Windows restricts which process can call SetForegroundWindow.
        /// By attaching the target thread's input queue to the current foreground
        /// thread's input queue we bypass that restriction.
        /// </summary>
        private static void ForceSetForegroundWindow(IntPtr hWnd)
        {
            uint targetThread = GetWindowThreadProcessId(hWnd, IntPtr.Zero);
            uint foregroundThread = GetWindowThreadProcessId(GetForegroundWindow(), IntPtr.Zero);

            if (targetThread != foregroundThread)
            {
                AttachThreadInput(foregroundThread, targetThread, true);
                SetForegroundWindow(hWnd);
                AttachThreadInput(foregroundThread, targetThread, false);
            }
            else
            {
                SetForegroundWindow(hWnd);
            }
        }

        [HttpGet("select-folder")]
        public IActionResult SelectFolder()
        {
            string selectedPath = "";
            var thread = new Thread(() =>
            {
                using var form = new System.Windows.Forms.Form();
                form.WindowState = System.Windows.Forms.FormWindowState.Normal;
                form.StartPosition = System.Windows.Forms.FormStartPosition.Manual;
                form.Location = new System.Drawing.Point(0, 0);
                form.Size = new System.Drawing.Size(1, 1);
                form.FormBorderStyle = System.Windows.Forms.FormBorderStyle.None;
                form.ShowInTaskbar = false;
                form.TopMost = true;
                form.Shown += (_, _) =>
                {
                    // Layer 1: show the hidden owner form
                    ShowWindow(form.Handle, SW_SHOW);
                    // Layer 2: pin it to the absolute top of the Z-order
                    SetWindowPos(form.Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);
                    // Layer 3: steal foreground focus from the browser/Electron window
                    ForceSetForegroundWindow(form.Handle);
                    form.Activate();
                    form.BringToFront();

                    using var dialog = new System.Windows.Forms.FolderBrowserDialog();
                    dialog.Description = "Select a project folder for AI file operations";
                    dialog.ShowNewFolderButton = true;
                    var result = dialog.ShowDialog(form);
                    if (result == System.Windows.Forms.DialogResult.OK && !string.IsNullOrEmpty(dialog.SelectedPath))
                    {
                        selectedPath = dialog.SelectedPath;
                    }
                    form.Close();
                };
                System.Windows.Forms.Application.Run(form);
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            return Ok(new { path = selectedPath });
        }

        [HttpGet("list")]
        public async Task<IActionResult> ListFiles([FromQuery] string folder, [FromQuery] string path = "")
        {
            if (string.IsNullOrEmpty(folder))
                return BadRequest(new { error = "folder parameter is required" });

            var result = await _toolService.ExecuteListFiles(folder, path);
            return Ok(result);
        }

        [HttpGet("read")]
        public async Task<IActionResult> ReadFile([FromQuery] string folder, [FromQuery] string path)
        {
            if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(path))
                return BadRequest(new { error = "folder and path parameters are required" });

            var result = await _toolService.ExecuteReadFile(folder, path);
            return Ok(new { content = result });
        }

        [HttpPost("write")]
        public async Task<IActionResult> WriteFile([FromBody] WriteFileRequest req)
        {
            if (string.IsNullOrEmpty(req.Folder) || string.IsNullOrEmpty(req.Path))
                return BadRequest(new { error = "folder and path are required" });

            var result = await _toolService.ExecuteWriteFile(req.Folder, req.Path, req.Content);
            return Ok(new { result });
        }
    }

    public class WriteFileRequest
    {
        public string Folder { get; set; }
        public string Path { get; set; }
        public string Content { get; set; }
    }
}
