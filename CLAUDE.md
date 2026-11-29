# Vortexs Live — contexto para Claude Code

Programa de Windows (C# WinForms, .NET Framework 4, C# 5, compilado con `build.bat`/`csc`) de delay dinámico y multistream para OBS de **Vortexs** (streamer de VALORANT en Twitch y Kick). Antes se llamaba **StreamDelay**: todo debe llamarse Vortexs Live. Habla siempre en **español**.

## Cómo trabaja el dueño
- Prioridad: que sus directos salgan siempre en **1080p**.
- Antes de subir cambios quiere que todo esté explicado (guía `GUIA.html`, `LEEME.txt`, textos de la app y web en `web/`).
- Estilo visual: colores de su canal (amarillo y morado claro sobre fondo casi negro) y el de su web vortexs.es. Vortexs Post y Vortexs Clips copian este estilo.
- Se vende por suscripción: prueba 3 días, Básico 5 €/mes (delay, multistream, título/categoría, avisos del delay en el chat), Completo 8 €/mes (además clips, chat conjunto con moderación, overlays, Mando). Solo mes a mes. Cada licencia vale en un solo PC. Hay claves de regalo de un solo uso.
- La moderación del chat multiplataforma es solo suya (sin enlace para mods).
- Ideas pendientes que pidió: multistream a TikTok en vertical (sin delay en TikTok), chat de TikTok en el chat conjunto, cambiar título/categoría también en TikTok, y un anuncio automático al empezar directo (post en X con enlace de Twitch en el hilo y captura para historias de TikTok/Instagram), todo gratis sin APIs de pago.

## Repositorio y versiones
- `.github/workflows/compilar.yml` compila en cada push a `main` (y adjunta el ZIP a las Releases); `web.yml` publica la web de `web/` en GitHub Pages.
- La app se actualiza sola desde las Releases. Firmado y empaquetado: `firmar.ps1`, `empaquetar.ps1`, `instalador/`.
- Escribe `%APPDATA%\VortexsLive\delay_log.csv` con el delay real de cada momento; Vortexs Clips lo usa para sincronizar VODs.

## Relacionado
- Vortexs Post (repo privado `manuelferjo/VortexsPost`): su app de subidas; usa el mismo bot de Telegram para avisos.
- Vortexs Clips (`manuelferjo/VortexsClips`): recorta jugadas de sus VODs.
