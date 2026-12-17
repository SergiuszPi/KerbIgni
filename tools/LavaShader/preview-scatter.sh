#!/bin/bash
# Предпросмотр россыпей: копирует сетки из плагина в проект Unity и рисует картинки в tools/LavaShader/out/scatter_*.png.
# Нужна закрытая копия проекта в редакторе; иначе задать KERBIGNI_REPO (см. DEVELOPMENT.md, шейдер лавы).
set -e
cd "$(dirname "$0")"
mkdir -p Assets/Generated
sed 's/internal static class ScatterMeshes/public static class ScatterMeshes/' ../../plugin/src/KerbIgni.Plugin/ScatterMeshes.cs > Assets/Generated/ScatterMeshes.cs
"/c/Program Files/Unity/Hub/Editor/2019.4.18f1/Editor/Unity.exe" -batchmode -quit -projectPath . -logFile out/scatter.log -executeMethod Build.Scatter
