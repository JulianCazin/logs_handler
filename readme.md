# Logs Handler

Logs visualizer and handler.

Requirements:
  - 1 exposed port (8080)
  - 1 Frontend
  - 1 Treater (Python)
  - 1 Backend (C#)
  - 1 DB (NoSQL favorite over SGBD)

Features:
  - Import data to DB
  - Visualize stored data
  - Search stored data

Treater will check if incoming datas are not already inserted. To improve check, it's recommended to create a hash for each line/file and store it as a field.

## Nginx config
```
server {
    listen 8080;

    location / {
        proxy_pass http://front:3000/index.html;
    }

    location /api/ {
        proxy_pass http://treater:8000/;
    }

}
```

## Treater (Python FastAPI + tâches)

## Backend (C# ASP.NET)

## DB (PostgresSQL + TimescaleDB)