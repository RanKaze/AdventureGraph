import { execSync } from "child_process";
import { existsSync } from "fs";
import { resolve } from "path";

const BUILD_OUTPUT = resolve("..", "build");

console.log("[build] Killing AdventureGraph.exe...");
try { execSync("taskkill /f /im AdventureGraph.exe 2>nul", { stdio: "ignore" }); } catch {}
console.log("[build] Killing app-builder.exe...");
try { execSync("taskkill /f /im app-builder.exe 2>nul", { stdio: "ignore" }); } catch {}

execSync("npx tsc -b && npx vite build", { stdio: "inherit", shell: true });

execSync(`npx electron-builder --win dir --c.directories.output="${BUILD_OUTPUT}"`, {
  stdio: "inherit",
  shell: true,
});

const destExe = `${BUILD_OUTPUT}\\win-unpacked\\AdventureGraph.exe`;
if (existsSync(destExe)) {
  console.log("[build] Result at: " + destExe);
}

console.log("[build] Done!");
