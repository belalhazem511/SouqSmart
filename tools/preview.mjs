// Run the demo on loopback only. Never enable portal previews on a public host.
import { spawn } from "node:child_process";
import { createRequire } from "node:module";
import { resolve } from "node:path";

const apps = ["storefront", "admin", "company"];
const servers = apps.map((app, index) => {
  const cwd = resolve("apps", app);
  const require = createRequire(resolve(cwd, "package.json"));
  const port = String(3000 + index);
  console.log(app, "http://127.0.0.1:" + port + "/en");
  return spawn(
    process.execPath,
    [require.resolve("next/dist/bin/next"), "start", "-H", "127.0.0.1", "-p", port],
    {
      cwd,
      stdio: "inherit",
      env: { ...process.env, SOUQ_ALLOW_PUBLIC_PREVIEW: "1" },
    },
  );
});
function shutdown() {
  for (const server of servers) if (!server.killed) server.kill();
}
for (const server of servers)
  server.on("exit", (code) => {
    if (code) process.exitCode = code;
    shutdown();
  });
process.on("SIGINT", shutdown);
process.on("SIGTERM", shutdown);
