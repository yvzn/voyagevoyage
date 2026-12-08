// Aspire TypeScript AppHost
// For more information, see: https://aspire.dev

import { createConnection } from 'node:net';
import { mkdirSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { createBuilder, HealthStatus } from './.aspire/modules/aspire.mjs';

const builder = await createBuilder();
const infrastructure = process.env.VOYAGEVOYAGE_INFRA ?? 'local';
if (infrastructure !== 'local' && infrastructure !== 'docker') {
    throw new Error('VOYAGEVOYAGE_INFRA must be "local" or "docker".');
}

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

let azurite;
let postgres;

if (infrastructure === 'docker') {
    const uid = process.getuid?.();
    const gid = process.getgid?.();
    if (uid === 0) {
        throw new Error('Run the AppHost as a non-root user so both modes can access the shared data.');
    }

    const postgresData = fileURLToPath(new URL('../db/storage/pgdata', import.meta.url));
    const azuriteData = fileURLToPath(new URL('../db/storage/data', import.meta.url));
    mkdirSync(postgresData, { recursive: true });
    mkdirSync(azuriteData, { recursive: true });

    await builder.addHealthCheck('azurite_blob_tcp', tcpCheck('127.0.0.1', 10000));
    await builder.addHealthCheck('azurite_queue_tcp', tcpCheck('127.0.0.1', 10001));
    await builder.addHealthCheck('azurite_table_tcp', tcpCheck('127.0.0.1', 10002));

    azurite = builder.addContainer('azurite', 'mcr.microsoft.com/azure-storage/azurite')
        .withImageTag('3.35.0')
        .withBindMount(azuriteData, '/data');
    await azurite.withArgs([
        'azurite', '--location', '/data', '--skipApiVersionCheck',
        '--blobHost', '0.0.0.0', '--queueHost', '0.0.0.0', '--tableHost', '0.0.0.0',
    ]);
    await azurite.withEndpoint({ port: 10000, targetPort: 10000, scheme: 'tcp', name: 'blob', isProxied: false })
        .withEndpoint({ port: 10001, targetPort: 10001, scheme: 'tcp', name: 'queue', isProxied: false })
        .withEndpoint({ port: 10002, targetPort: 10002, scheme: 'tcp', name: 'table', isProxied: false });
    await azurite.withHealthCheck('azurite_blob_tcp')
        .withHealthCheck('azurite_queue_tcp')
        .withHealthCheck('azurite_table_tcp');

    postgres = builder.addContainer('postgres', 'postgres')
        .withImageTag('17-alpine')
        .withBindMount(postgresData, '/var/lib/postgresql/data');
    if (uid !== undefined && gid !== undefined) {
        await postgres.withContainerRuntimeArgs(['--user', `${uid}:${gid}`]);
        await azurite.withContainerRuntimeArgs(['--user', `${uid}:${gid}`]);
    }
    await postgres.withEnvironment('POSTGRES_USER', 'postgres')
        .withEnvironment('POSTGRES_PASSWORD', 'changeme')
        .withEnvironment('POSTGRES_DB', 'postgres')
        .withEnvironment('POSTGRES_INITDB_ARGS', '--locale=en_US.UTF-8 --encoding=UTF8');
    await postgres.withEndpoint({ port: 5432, targetPort: 5432, scheme: 'tcp', name: 'postgres', isProxied: false });
    await postgres.withHealthCheck('postgres_tcp');
    await postgres.waitFor(azurite);
} else {
    azurite = builder.addJavaScriptApp('azurite', '../db')
        .withNpm({ install: true, installCommand: 'install' })
        .withRunScript('azurite');

    postgres = builder.addJavaScriptApp('postgres', '../db')
        .withNpm({ install: false })
        .withRunScript('postgres:run')
        .withHealthCheck('postgres_tcp')
        .waitFor(azurite);
}

const server = builder.addDotnetProject('server', '../server/VoyageVoyage.Server/VoyageVoyage.Server.csproj')
    .waitFor(azurite)
    .waitFor(postgres);

// Azure Functions (dotnet isolated) app, started with dotnet run, needs storage emulator.
// batch references the server project: wait for server so both don't build
// VoyageVoyage.Server.dll at the same time (file lock errors)
await builder.addDotnetProject('batch', '../batch/batch.csproj')
    .waitFor(azurite)
    .waitFor(postgres)
    .waitFor(server)
    .withUrl("http://localhost:7137/api/Health", { displayText: "Health" });

// Calendar sync function app (ICS endpoint), default Functions port 7071.
// Needs sync/src/local.settings.json (copy sync/src/local.settings.json.example).
await builder.addDotnetProject('sync', '../sync/src/sync.csproj')
    .waitFor(azurite);

// OCR function app (meal receipts, Tesseract). Opt-in: set VOYAGEVOYAGE_OCR=1 to start it.
// Windows only: the Tesseract native libraries and the win-x64 runtime identifier
// are not available on Linux/macOS. Needs ocr/src/VoyageOcr.Functions/local.settings.json
// (copy local.settings.sample.json). Listens on port 7138 (see launchSettings.json).
const ocrEnabled = process.env.VOYAGEVOYAGE_OCR;
if (ocrEnabled === '1' || ocrEnabled === 'true') {
    if (process.platform !== 'win32') {
        throw new Error('VOYAGEVOYAGE_OCR is only supported on Windows (Tesseract native libraries are win-x64).');
    }
    await builder.addDotnetProject('ocr', '../ocr/src/VoyageOcr.Functions/VoyageOcr.Functions.csproj')
        .waitFor(azurite);
    // Turns on the meal receipt cross-check in the server (no function key needed locally).
    await server.withEnvironment('Ocr__MealReceiptUrl', 'http://localhost:7138/api/receipts/meal');
} else if (process.env.VOYAGEVOYAGE_OCR_URL) {
    // Or use a deployed OCR function (works on any OS): set VOYAGEVOYAGE_OCR_URL to its
    // .../api/receipts/meal endpoint and VOYAGEVOYAGE_OCR_KEY to its function key.
    await server.withEnvironment('Ocr__MealReceiptUrl', process.env.VOYAGEVOYAGE_OCR_URL)
        .withEnvironment('Ocr__FunctionKey', process.env.VOYAGEVOYAGE_OCR_KEY ?? '');
}

await builder.addJavaScriptApp('front', '../front')
    .withUrl("http://localhost:4200")
    .withRunScript('start');

await builder.build().run();

