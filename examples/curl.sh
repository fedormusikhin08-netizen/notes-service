#!/usr/bin/env bash
set -e

echo "health"
curl -s http://localhost:8091/health
echo

echo "notes"
curl -s http://localhost:8091/notes
echo

echo "create note"
curl -s -X POST http://localhost:8091/notes \
  -H "Content-Type: application/json" \
  -d '{"title":"Список дел","body":"Проверить API и дописать README","tags":["работа","планы"]}'
echo

echo "search API"
curl -s "http://localhost:8092/search?q=API"
echo

echo "search tag"
curl -s "http://localhost:8092/search/tag/идеи"
echo

echo "export markdown"
curl -s http://localhost:8093/export/markdown
echo
