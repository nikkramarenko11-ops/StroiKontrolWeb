# Веб-ориентированная система мониторинга ремонтно-строительных работ «СтройКонтроль»

Учебный программный комплекс, разработанный в рамках цикла лабораторных работ по дисциплине **«Инженерия программного обеспечения»** (ДонНТУ, 2026 г.).  
**Выполнил:** студент группы ИС-23а Крамаренко Н. В.  
**Преподаватели:** Землянская С. Ю., Мариничев И. И.

---

## 📌 Описание проекта и реализованный функционал

Проект автоматизирует ключевой бизнес-сценарий **«Заполнить чек-лист выполненных работ»** (функциональный блок **А5**) и подсистему **«Формирование отчетов»** (**А6**):
1. **Просмотр и фильтрация:** вывод списка выполненных работ по объектам ремонта, находящимся в статусе «В работе».
2. **Оперативный ввод и авторасчет (CRUD):** фиксация фактически выполненных объемов работ прорабом на объекте; автоматическое умножение объемов на базовый тариф каталога на стороне сервера (исключает ручные ошибки и подтасовку цен).
3. **Валидация данных:** клиентская и серверная проверка корректности ввода (блокировка нулевых и отрицательных объемов, проверка обязательных полей).
4. **Модуль регламентированной отчетности в Excel (ЛР №5):**
   * **Простой отчет:** «Прейскурант строительных услуг и расценок» (выгрузка каталога с тарифами).
   * **Сложный отчет № 1:** Унифицированная форма **№ КС-2** («Акт о приемке выполненных работ», ОКУД 0322005) с кодами Госкомстата, шапкой участников (Инвестор, Заказчик, Подрядчик), расчетом сметы, формулой НДС 20% и местами под подписи.
   * **Сложный отчет № 2:** Унифицированная форма **№ КС-6а** («Журнал учета выполненных работ и затрат по объектам») с автоматическим суммированием площадей и финансовых затрат по всем объектам формулами Excel `=SUM(...)`.

---

## 🛠 Стек технологий

* **Платформа:** .NET 8.0 SDK (C# 12)
* **Фреймворк:** ASP.NET Core MVC (Razor Views, Tag Helpers)
* **Доступ к данным (ORM):** Entity Framework Core 8.0 (Code-First / Reverse mapping)
* **СУБД:** PostgreSQL 14+ (провайдер `Npgsql.EntityFrameworkCore.PostgreSQL`)
* **Генерация отчетов:** `EPPlus 7` (библиотека OpenXML без зависимостей от MS Office)
* **Среда разработки:** Visual Studio Code / Visual Studio 2022

---

## 🚀 Пошаговая инструкция по запуску с нуля

### 1. Системные требования
Перед запуском на компьютере должны быть установлены:
* [.NET 8.0 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/8.0)
* СУБД [PostgreSQL](https://www.postgresql.org/download/) (с запущенной службой и установленным pgAdmin или psql)

---

### 2. Развертывание базы данных PostgreSQL

1. Откройте **pgAdmin** (или терминал `psql`) и подключитесь к локальному серверу PostgreSQL.
2. Создайте базу данных `stroikontrol` командой:
```sql
CREATE DATABASE stroikontrol;
Подключитесь к созданной базе данных stroikontrol и выполните следующий полный SQL-скрипт (создаст структуру 4 связанных таблиц и заполнит их стартовыми тестовыми данными):
SQL
-- 1. Таблица сотрудников (прорабы, мастера)
CREATE TABLE employees (
    id SERIAL PRIMARY KEY,
    full_name VARCHAR(150) NOT NULL,
    phone VARCHAR(20) NOT NULL,
    position VARCHAR(80) NOT NULL,
    specialty VARCHAR(100) NOT NULL
);

-- 2. Таблица официального каталога услуг с тарифами
CREATE TABLE services (
    id SERIAL PRIMARY KEY,
    name VARCHAR(200) NOT NULL,
    unit VARCHAR(20) NOT NULL,
    base_price NUMERIC(12, 2) NOT NULL CHECK (base_price > 0)
);

-- 3. Таблица объектов ремонта
CREATE TABLE repair_objects (
    id SERIAL PRIMARY KEY,
    employee_id INT NOT NULL REFERENCES employees(id) ON DELETE RESTRICT,
    address VARCHAR(250) NOT NULL,
    area NUMERIC(10, 2) NOT NULL CHECK (area > 0),
    contract_number VARCHAR(50) NOT NULL,
    status VARCHAR(30) NOT NULL
);

-- 4. Таблица позиций чек-листа выполненных работ
CREATE TABLE checklist_items (
    id SERIAL PRIMARY KEY,
    repair_object_id INT NOT NULL REFERENCES repair_objects(id) ON DELETE RESTRICT,
    service_id INT NOT NULL REFERENCES services(id) ON DELETE RESTRICT,
    actual_volume NUMERIC(10, 2) NOT NULL CHECK (actual_volume > 0),
    is_completed BOOLEAN NOT NULL DEFAULT TRUE,
    cost NUMERIC(12, 2) NOT NULL CHECK (cost >= 0)
);

-- Тестовые данные: сотрудники
INSERT INTO employees (full_name, phone, position, specialty) VALUES
('Иванов Иван Иванович', '+7 (900) 123-45-67', 'Прораб', 'Общестроительные работы'),
('Петров Алексей Сергеевич', '+7 (900) 765-43-21', 'Мастер', 'Отделочные работы');

-- Тестовые данные: каталог строительных услуг
INSERT INTO services (name, unit, base_price) VALUES
('Штукатурка стен по маякам', 'м²', 650.00),
('Укладка керамической плитки', 'м²', 1200.00),
('Грунтование стен', 'м²', 120.00),
('Стяжка пола цементная', 'м²', 550.00),
('Покраска стен в два слоя', 'м²', 320.00);

-- Тестовые данные: объекты ремонта (3 активных "В работе" + 1 "Сдан")
INSERT INTO repair_objects (employee_id, address, area, contract_number, status) VALUES
(1, 'ул. Ленина, д. 45, кв. 12', 64.50, '104-КР', 'В работе'),
(1, 'пр. Мира, д. 18, офис 3', 112.00, '112-КР', 'В работе'),
(1, 'бул. Пушкина, д. 7, кв. 29', 48.00, '119-КР', 'В работе'),
(2, 'ул. Артема, д. 90, кв. 5', 55.00, '098-КР', 'Сдан');

-- Тестовые данные: выполненные работы
INSERT INTO checklist_items (repair_object_id, service_id, actual_volume, is_completed, cost) VALUES
(1, 1, 42.50, TRUE, 27625.00),
(1, 2, 18.00, TRUE, 21600.00);
3. Настройка строки подключения приложения
Откройте файл appsettings.json в корне проекта и при необходимости скорректируйте пароль вашей учетной записи PostgreSQL (параметр Password):
JSON
{
  "ConnectionStrings": {
    "Default": "Host=localhost;Port=5432;Database=stroikontrol;Username=postgres;Password=ВАШ_ПАРОЛЬ_ОТ_POSTGRES"
  }
}
4. Клонирование, сборка и запуск проекта
В терминале (Command Prompt, PowerShell, Git Bash или терминал VS Code) выполните следующие команды:
Bash
# 1. Клонирование репозитория (если скачивается с GitVerse)
git clone https://gitverse.ru/NikitaKramarenko/StroiKontrolWeb.git
cd StroiKontrolWeb

# 2. Восстановление зависимостей NuGet
dotnet restore

# 3. Компиляция проекта
dotnet build

# 4. Запуск веб-сервера
dotnet run
После выполнения команды в консоли отобразится порт запуска приложения:
Text
info: Microsoft.Hosting.Lifetime[14]
      Now listening on: http://localhost:5297