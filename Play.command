#!/bin/sh
# Double-click in Finder to play. Opening Godot itself can fail with "Failed to load .NET runtime".
exec "$(dirname "$0")/tools/godot"
