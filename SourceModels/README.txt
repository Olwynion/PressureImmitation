TrainingStand.blend — исходный стенд для редактирования в Blender.
В корпусах «Основа» и «Основа.001» устранены самопересечения и настроена триангуляция перед экспортом. Габариты и исходная форма сохранены.

После правки сохраните TrainingStand.blend и запустите export_sensor_housings.py через Blender:
blender --background --python export_sensor_housings.py

Скрипт экспортирует только корпуса ПД-2 и ПД-3 в Pressure Imitation/Assets/3D models/SensorHousings.fbx с масштабом, принятым в существующей сцене. Unity переимпортирует файл автоматически. Сцена использует меши непосредственно из FBX; материалы заданы на исходных объектах сцены.
Исходные меши в VisualEnhanced/Converted сохранены как эталон формы для тестов.
