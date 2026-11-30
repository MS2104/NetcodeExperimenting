#!/usr/bin/env bash
# Runs on the server. Uploaded and started by Deploy-Server.ps1.
# Swaps in the new build and goes back to the previous one if it does not start.
set -euo pipefail
cd "$HOME"

SERVICE=netcode-server
LIVE=UbuntuServerBuild
NEW=UbuntuServerBuild.new
PREV=UbuntuServerBuild.rollback
EXE=NetcodeExperimenting.x86_64

echo "Unpacking..."
rm -rf "$NEW"
mkdir "$NEW"
tar -xzf netcode-server.tar.gz -C "$NEW"
test -f "$NEW/$EXE" || { echo "The package has no $EXE."; exit 1; }
chmod -R u+rwX,go+rX "$NEW"
chmod +x "$NEW/$EXE"

# Waits for this run of the service to report that it is listening.
wait_until_listening() {
    local id
    for _ in $(seq 1 45); do
        sleep 1
        id=$(systemctl show -p InvocationID --value "$SERVICE")
        if [ -n "$id" ] && sudo journalctl _SYSTEMD_INVOCATION_ID="$id" --no-pager 2>/dev/null |
                grep -F "[DedicatedServer] Listening on UDP"; then
            systemctl is-active --quiet "$SERVICE" && return 0
        fi
    done
    return 1
}

echo "Restarting the server (connected players will be dropped)..."
sudo systemctl stop "$SERVICE"
if [ -d "$LIVE" ]; then
    rm -rf "$PREV"
    mv "$LIVE" "$PREV"
fi
mv "$NEW" "$LIVE"

if sudo systemctl start "$SERVICE" && wait_until_listening; then
    rm -f netcode-server.tar.gz netcode-deploy-remote.sh
    exit 0
fi

echo "The new build did not start. Its last log lines:"
sudo journalctl -u "$SERVICE" -n 30 --no-pager || true

if [ -d "$PREV" ]; then
    echo "Restoring the previous build..."
    sudo systemctl stop "$SERVICE"
    rm -rf UbuntuServerBuild.failed
    mv "$LIVE" UbuntuServerBuild.failed
    mv "$PREV" "$LIVE"
    if sudo systemctl start "$SERVICE" && wait_until_listening; then
        echo "The previous build is running again."
    else
        echo "The previous build did not start either."
    fi
fi
exit 1
