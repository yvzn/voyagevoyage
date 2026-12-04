// Aspire TypeScript AppHost
// For more information, see: https://aspire.dev

import { createBuilder } from './.aspire/modules/aspire.mjs';

const builder = await createBuilder();

// Add your resources here:
// Azurite storage emulator: runs `npm run azurite` in db (npm install first)
const azurite = builder.addJavaScriptApp('azurite', '../db')
    .withNpm({ install: true, installCommand: 'install' })
    .withRunScript('azurite');

await builder.addCSharpApp('server', '../server/VoyageVoyage.Server/VoyageVoyage.Server.csproj')
    .waitFor(azurite);

// Azure Functions (dotnet isolated) app, started with dotnet run, needs storage emulator
await builder.addCSharpApp('batch', '../batch/batch.csproj')
    .waitFor(azurite)
    .withUrl("http://localhost:7137/api/Health", { displayText: "Health" });

await builder.addJavaScriptApp('front', '../front')
    .withUrl("http://localhost:4200")
    .withRunScript('start');

await builder.build().run();

