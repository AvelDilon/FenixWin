# Fenix52 для Windows

Диагностика Volvo V70 с B5252S и Fenix 5.2. Версия 2.3.0, Windows x64, .NET Framework 4.x, кабель KKL с FT232R и переключателем K-line.

* Поток двигателя на контакте 3, 10400 бод, 8N1. Профиль 92 байтов в profiles/B5252S-92.json.
* Чтение кодов двигателя, ABS и SRS. Стирание с подтверждением и повторной проверкой.
* Выборочные проверки DTM4 для B5252S с кондиционером.
* Автоматическая запись сеанса в Logs. Архив открывается также в [FenixAndroid](https://github.com/AvelDilon/FenixAndroid) при наличии записи потока.

## Сборка и тесты

Нужны Windows с .NET Framework 4.x и компилятором csc.exe, PowerShell и Python 3.10+ в PATH. Скачайте [FTDI CDM 2.12.36.20 WHQL](https://ftdichip.com/wp-content/uploads/2025/03/CDM-v2.12.36.20-WHQL-Certified.zip) и поместите ZIP без переименования в drivers/. Скрипт сверяет SHA256 архива и подпись DLL. Сведения о поставщике и контрольные суммы приведены в Driver-provenance.txt.

~~~powershell
.\prepare-build.ps1
.\build.ps1 -Platform x64
~~~

Результат в dist-x64. Тесты запускаются в конце сборки. Для работы с машиной установите драйвер FTDI. Сценарии без оборудования используют синтетические данные.

Для выпуска пакета дополнительно нужны ReportLab, шрифты Segoe UI и подписанный CDM2123620_Setup.exe из комплекта FTDI в dist-x64/drivers/.

~~~powershell
python output/pdf/build_test_guide.py
New-Item -ItemType Directory -Force verification
python package.py
~~~

Проверяйте маркировку переключателя на конкретном кабеле. Выполняйте подготовку и проверки на неподвижном автомобиле. Команды DTM4 могут включить вентилятор, бензонасос и форсунки. Рабочие формулы профиля основаны на анализе прошивки и наблюдениях. Полное соответствие всех полей конкретному ЭБУ не установлено.
