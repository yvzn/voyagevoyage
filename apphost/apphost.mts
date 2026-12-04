// Aspire TypeScript AppHost
// For more information, see: https://aspire.dev

import { createConnection } from 'node:net';
import { createBuilder, HealthStatus } from './.aspire/modules/aspire.mjs';

const builder = await createBuilder();

// TCP health check: healthy once something accepts connections on host:port
const tcpCheck = (host: string, port: number) => () =>
    new Promise<{ status: HealthStatus; description?: string }>((resolve) => {
        const socket = createConnection({ host, port, timeout: 1000 });
        const done = (status: HealthStatus, description?: string) => {
            socket.destroy();
            resolve({ status, description });
        };
        socket.once('connect', () => done(HealthStatus.Healthy));
        socket.once('timeout', () => done(HealthStatus.Unhealthy, `timeout on ${host}:${port}`));
        socket.once('error', (e) => done(HealthStatus.Unhealthy, e.message));
    });

await builder.addHealthCheck('postgres_tcp', tcpCheck('127.0.0.1', 5432));

// Add your resources here:
// Azurite storage emulator: runs `npm run azurite` in db (npm install first)
const azurite = builder.addJavaScriptApp('azurite', '../db')
    .withNpm({ install: true, installCommand: 'install' })
    .withRunScript('azurite');

// PostgreSQL: foreground `postgres` (not daemonized) so Aspire can stop it and show its logs;
const postgres = builder.addJavaScriptApp('postgres', '../db')
    .withNpm({ install: false })
    .withRunScript('postgres:run')
    .withHealthCheck('postgres_tcp')
    .waitFor(azurite);

const server = builder.addCSharpApp('server', '../server/VoyageVoyage.Server/VoyageVoyage.Server.csproj')
    .waitFor(azurite)
    .waitFor(postgres);

// Azure Functions (dotnet isolated) app, started with dotnet run, needs storage emulator.
// batch references the server project: wait for server so both don't build
// VoyageVoyage.Server.dll at the same time (file lock errors)
await builder.addCSharpApp('batch', '../batch/batch.csproj')
    .waitFor(azurite)
    .waitFor(postgres)
    .waitFor(server)
    .withUrl("http://localhost:7137/api/Health", { displayText: "Health" });

// Calendar sync function app (ICS endpoint), default Functions port 7071.
// Needs sync/local.settings.json (copy sync/local.settings.json.example).
// Also references the server project: wait for server to avoid build file locks
await builder.addCSharpApp('sync', '../sync/sync.csproj')
    .waitFor(azurite)
    .waitFor(postgres)
    .waitFor(server);

await builder.addJavaScriptApp('front', '../front')
    .withUrl("http://localhost:4200")
    .withRunScript('start');

await builder.build().run();

