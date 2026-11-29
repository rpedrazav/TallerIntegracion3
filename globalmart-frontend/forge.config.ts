import path from 'path';
import type { ForgeConfig } from '@electron-forge/shared-types';
import { MakerSquirrel } from '@electron-forge/maker-squirrel';
import { MakerZIP } from '@electron-forge/maker-zip';
import { MakerDeb } from '@electron-forge/maker-deb';
import { MakerRpm } from '@electron-forge/maker-rpm';
import { AutoUnpackNativesPlugin } from '@electron-forge/plugin-auto-unpack-natives';
import { WebpackPlugin } from '@electron-forge/plugin-webpack';
import { FusesPlugin } from '@electron-forge/plugin-fuses';
import { FuseV1Options, FuseVersion } from '@electron/fuses';

import { mainConfig } from './webpack.main.config';
import { rendererConfig } from './webpack.renderer.config';

const iconIcoPath = path.resolve(__dirname, 'assets', 'icon.ico');

const config: ForgeConfig = {
  packagerConfig: {
    asar: true,
    name: 'GlobalMart',
    executableName: 'GlobalMart',
    icon: path.resolve(__dirname, 'assets', 'icon'),
  },
  rebuildConfig: {},
  makers: [
    new MakerSquirrel({
      name: 'GlobalMart',
      authors: 'Equipo GlobalMart OS',
      description: 'GlobalMart — Punto de Venta y Administración',
      exe: 'GlobalMart.exe',
      setupExe: 'GlobalMart-Setup.exe',
      setupIcon: iconIcoPath,
    }),
    new MakerZIP({}, ['darwin']),
    new MakerRpm({}),
    new MakerDeb({}),
  ],
  plugins: [
    new AutoUnpackNativesPlugin({}),
    new WebpackPlugin({
      mainConfig,
      loggerPort: 9005,
      port: 3005,
      devContentSecurityPolicy: "default-src 'self' 'unsafe-inline' data:; script-src 'self' 'unsafe-eval' 'unsafe-inline' data:; connect-src 'self' http://localhost:* http://127.0.0.1:* https://auth-rpedraza.dev.censei.cl https://catalog-rpedraza.dev.censei.cl https://pos-rpedraza.dev.censei.cl https://inventory-rpedraza.dev.censei.cl https://tax-rpedraza.dev.censei.cl ws://localhost:*;",
      renderer: {
        config: rendererConfig,
        entryPoints: [
          {
            html: './src/index.html',
            js: './src/renderer.tsx',
            name: 'main_window',
            preload: {
              js: './src/preload.ts',
            },
          },
        ],
      },
    }),
    // Fuses are used to enable/disable various Electron functionality
    // at package time, before code signing the application
    new FusesPlugin({
      version: FuseVersion.V1,
      [FuseV1Options.RunAsNode]: false,
      [FuseV1Options.EnableCookieEncryption]: true,
      [FuseV1Options.EnableNodeOptionsEnvironmentVariable]: false,
      [FuseV1Options.EnableNodeCliInspectArguments]: false,
      [FuseV1Options.EnableEmbeddedAsarIntegrityValidation]: true,
      [FuseV1Options.OnlyLoadAppFromAsar]: true,
    }),
  ],
};

export default config;




