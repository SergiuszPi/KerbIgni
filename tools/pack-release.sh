#!/usr/bin/env bash
# Собирает архив для игроков release/KerbIgni-<версия>.zip: GitHub Releases и CKAN. Ничего не публикует.
#
# Запуск из Git Bash: tools/pack-release.sh. Нужны .NET SDK и установленная игра с Harmony (ссылки плагина).
#
# Всё берётся из последнего коммита, а не из рабочей папки: git archive раскладывает его в release/build. Проверку
# «дерево чистое», как у Kerb Navigator, здесь ставить нельзя: в корне всегда лежит незакоммиченный файл автора.
set -euo pipefail

cd "$(dirname "$0")/.."
root=$(pwd)
hash=$(git rev-parse --short HEAD)

if [ -n "$(git status --porcelain --untracked-files=no)" ]; then
    echo "Внимание: незакоммиченные правки в архив не войдут:" >&2
    git status --short --untracked-files=no >&2
fi

# Чистится только промежуточная папка: в release лежат архивы прошлых версий.
build="$root/release/build"
rm -rf "$root/release/build"
mkdir -p "$build/src" "$build/stage/GameData" "$build/check"
git -c core.autocrlf=false archive HEAD | tar -x -C "$build/src"
if [ -f KSP.local.props ]; then cp KSP.local.props "$build/src/"; fi

version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$build/src/plugin/Directory.Build.props" | head -1)
if [ -z "$version" ]; then
    echo "Не нашёл <Version> в plugin/Directory.Build.props." >&2
    exit 1
fi

# Прежний архив этой версии убирается сразу: после неудачной сборки его легко принять за новый.
zip="release/KerbIgni-$version.zip"
rm -f "$zip"

# Хеш передаётся явно: в выгрузке нет своей папки .git, а по хешу в DLL видно, из какого коммита архив.
dotnet build "$build/src/plugin/src/KerbIgni.Plugin" -c Release -v q -p:SourceRevisionId="$hash"
# KerbRelic, если он есть, лежит рядом с репозиторием, а не с выгрузкой.
dotnet run -c Release --project "$build/src/tools/Checks" -- --root "$(cygpath -w "$build/src")" --relic "$(cygpath -w "$root/..")\\KerbRelic"

mod="$build/stage/GameData/KerbIgni"
cp -r "$build/src/mod/KerbIgni" "$mod"
mkdir -p "$mod/Plugins"
cp "$build/src/plugin/src/KerbIgni.Plugin/bin/Release/net472/KerbIgni.dll" "$mod/Plugins/"
cp "$build/src/LICENSE" "$build/src/README.md" "$build/src/README.ru.md" "$mod/"

# bsdtar из Windows пишет настоящий zip с прямыми слэшами; tar из Git Bash - нет.
/c/Windows/System32/tar.exe -a -c -f "$zip" -C "release/build/stage" GameData

# Проверяется сам архив, а не то, из чего он собран.
/c/Windows/System32/tar.exe -x -f "$zip" -C "release/build/check"
diff -r "$build/stage" "$build/check"
extra=$(cd "$build/check" && find . \( -name '*_tuned.txt' -o -name '*.old' -o -name '*.pdb' -o -name 'Cache' -o -name 'идеи.txt' -o -name 'feedback.txt' \
    -o -name '*.dll' ! -name 'KerbIgni.dll' \) -print)
if [ -n "$extra" ]; then
    echo "В архиве лишнее:" >&2
    echo "$extra" >&2
    rm -f "$zip"
    exit 1
fi
if ! grep -aq "$hash" "$build/check/GameData/KerbIgni/Plugins/KerbIgni.dll"; then
    echo "В KerbIgni.dll нет хеша $hash: плагин собран не из этого коммита." >&2
    rm -f "$zip"
    exit 1
fi

files=$(find "$build/check" -type f | wc -l)
rm -rf "$root/release/build"
echo
echo "Готово: $zip, версия $version, коммит $hash, файлов $files, $(du -h "$zip" | cut -f1)."
# Для описания релиза: по нему игрок сверит скачанное (SECURITY-CHECKS.md, п. 3).
echo "SHA-256: $(sha256sum "$zip" | cut -d' ' -f1)"
