CREATE TABLE IF NOT EXISTS notes (
    id SERIAL PRIMARY KEY,
    title TEXT NOT NULL UNIQUE,
    body TEXT NOT NULL DEFAULT '',
    tags TEXT[] NOT NULL DEFAULT '{}',
    created_at TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at TIMESTAMPTZ NOT NULL DEFAULT now()
);

CREATE INDEX IF NOT EXISTS idx_notes_tags
    ON notes USING GIN (tags);

INSERT INTO notes (title, body, tags)
VALUES
    (
        'План на неделю',
        'Созвон с командой во вторник, проверка макетов в среду, в четверг разобрать задачи по API.',
        ARRAY['работа', 'планы']
    ),
    (
        'Идеи для пет-проекта',
        'Сервис заметок с поиском по тегам и экспортом в Markdown. Можно добавить напоминания и общий доступ.',
        ARRAY['идеи', 'код']
    ),
    (
        'Книги на осень',
        'Дочитать «Чистый код», начать «Проектирование систем» и вернуться к заметкам по алгоритмам.',
        ARRAY['чтение']
    ),
    (
        'Рецепт сырников',
        'Творог 400 г, яйцо, две ложки муки, сахар по вкусу. Жарить на среднем огне по 3 минуты с каждой стороны.',
        ARRAY['дом', 'еда']
    )
ON CONFLICT (title) DO NOTHING;
