# Инструкция по импорту в Unity

## Структура папки
- **GJ_Character_Humanoid.fbx** — Основная модель персонажа (раздельные меши: тело, одежда, голова, волосы/усы, глаза, блики). Удобно для настройки и кастомизации.
- **GJ_Character_Humanoid_Merged.fbx** — Оптимизированная версия с единым мешем (минимальное количество Draw Calls).
- **GJ_Character_Humanoid.blend** — Исходный файл Blender со всеми настройками рига, материалов и текстур.
- **Textures/** — Папка со всеми текстурами (включая альтернативные скины).
- **Animations/** — Подготовленные циклы анимаций для Unity:
  - `Anim_Jogging_Loop.fbx` (Бег трусцой, 30 кадров, бесшовный цикл)
  - `Anim_Running_Loop.fbx` (Быстрый бег, 20 кадров, бесшовный цикл)

---

## Настройка в Unity (Mecanim Humanoid)

### 1. Настройка персонажа:
1. Перетащите папку `Export_Unity` в окно **Project** вашего Unity-проекта (в папку `Assets`).
2. Выберите файл **GJ_Character_Humanoid.fbx** (или Merged).
3. В окне **Inspector** перейдите во вкладку **Rig**:
   - Установите **Animation Type**: `Humanoid`
   - **Avatar Definition**: `Create From This Model`
   - Нажмите кнопку **Apply**.
   - *(Кости автоматически сопоставятся на 100% благодаря стандартным именам Unity Humanoid, появится зелёная галочка).*
4. Перейдите во вкладку **Materials**:
   - Нажмите **Extract Textures...** (если нужно извлечь) или Unity автоматически подключит текстуры из папки `Textures/`.

### 2. Настройка анимаций:
1. В папке `Animations` выберите **Anim_Jogging_Loop.fbx**:
   - Во вкладке **Rig** выберите **Animation Type**: `Humanoid`.
   - **Avatar Definition**: `Create From This Model` (или `Copy From Other Avatar` -> укажите аватар персонажа).
   - Нажмите **Apply**.
   - Во вкладке **Animation**:
     - Включите галочку **Loop Time** и **Loop Pose**.
     - Для параметров *Root Transform Rotation*, *Root Transform Position (Y)*, *Root Transform Position (XZ)* включите **Bake Into Pose**.
     - Нажмите **Apply**.
2. Повторите те же шаги для **Anim_Running_Loop.fbx**.

### 3. Запуск:
1. Создайте **Animator Controller** (ПКМ в Project -> Create -> Animator Controller).
2. Перетащите клипы `Jogging_Loop` и `Running_Loop` в окно Animator.
3. Перетащите модель персонажа на сцену и в компоненте **Animator** укажите созданный контроллер.
4. Нажмите **Play** — персонаж готов!
