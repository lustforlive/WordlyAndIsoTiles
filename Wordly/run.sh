#!/bin/sh
# Запуск Wordly — GUI (Avalonia, macOS / Windows / Linux)
# Использование: ./run.sh
set -e
cd "$(dirname "$0")"
exec dotnet run --project src/Wordly.Gui
