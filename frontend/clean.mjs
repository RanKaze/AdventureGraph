import { rmSync, existsSync } from "fs";
import { execSync } from "child_process";
import { resolve } from "path";

try { execSync("taskkill /f /im AdventureGraph.exe 2>nul", { stdio: "ignore" }); } catch {}
try { execSync("taskkill /f /im app-builder.exe 2>nul", { stdio: "ignore" }); } catch {}

["release", resolve("..", "build")].forEach((dir) => {
  if (existsSync(dir)) {
    rmSync(dir, { recursive: true, force: true });
    console.log("Removed " + dir);
  }
});
