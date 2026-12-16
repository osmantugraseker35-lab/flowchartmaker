#!/bin/sh
# flowchartmakerots'u yalnızca bu kullanıcı için kurar (yönetici şifresi gerekmez).
set -e
cd "$(dirname "$0")"
mkdir -p "$HOME/.local/bin" "$HOME/.local/share/applications" "$HOME/.local/share/icons/hicolor/192x192/apps"
install -m 755 flowchartmakerots "$HOME/.local/bin/flowchartmakerots"
install -m 644 flowchartmakerots.png "$HOME/.local/share/icons/hicolor/192x192/apps/flowchartmakerots.png"
sed "s|^Exec=flowchartmakerots|Exec=$HOME/.local/bin/flowchartmakerots|" flowchartmakerots.desktop > "$HOME/.local/share/applications/flowchartmakerots.desktop"
command -v update-desktop-database >/dev/null 2>&1 && update-desktop-database "$HOME/.local/share/applications" || true
echo "Kuruldu. Uygulama menüsünde 'flowchartmakerots' olarak görünür; terminalden 'flowchartmakerots' yazarak da açabilirsin."
