from pathlib import Path
from html import escape
import json
from reportlab.pdfgen import canvas
from reportlab.lib.colors import HexColor
from reportlab.lib.styles import ParagraphStyle
from reportlab.platypus import Paragraph, Table, TableStyle
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.lib.pagesizes import A4

ROOT=Path(__file__).resolve().parent
DEST=ROOT/'Fenix52.pdf'
pdfmetrics.registerFont(TTFont('Segoe','C:/Windows/Fonts/segoeui.ttf'))
pdfmetrics.registerFont(TTFont('SegoeBold','C:/Windows/Fonts/segoeuib.ttf'))
pdfmetrics.registerFontFamily('Segoe',normal='Segoe',bold='SegoeBold')
W,H=A4; M=42; CW=W-2*M
BG=HexColor('#151515'); PANEL=HexColor('#252525'); TEXT=HexColor('#f3f3f3'); MUTED=HexColor('#bcbcbc'); EDGE=HexColor('#505050')
styles={
 'body':ParagraphStyle('body',fontName='Segoe',fontSize=10.8,leading=15.3,textColor=TEXT),
 'small':ParagraphStyle('small',fontName='Segoe',fontSize=9.2,leading=12.7,textColor=MUTED),
 'table':ParagraphStyle('table',fontName='Segoe',fontSize=10,leading=13.5,textColor=TEXT),
 'title':ParagraphStyle('title',fontName='SegoeBold',fontSize=23,leading=28,textColor=TEXT),
 'h2':ParagraphStyle('h2',fontName='SegoeBold',fontSize=13,leading=17,textColor=TEXT),
}
c=canvas.Canvas(str(DEST),pagesize=A4)
c.setTitle('Fenix52 2.3.0 - полное тестирование и сохранение логов')
c.setAuthor('Проект «Машина»')
c.setSubject('Volvo V70 1998 B5252S; Windows 10 x64; FTDI KKL')
y=0; page=0; endings=[]

def para(txt,style='body',gap=8,x=None,width=None):
 global y
 p=Paragraph(txt,styles[style]);w,h=p.wrap(width or CW,H)
 if y-h<52:raise RuntimeError(f'Page {page} overflow: {txt[:80]} y={y} h={h}')
 p.drawOn(c,M if x is None else x,y-h);y-=h+gap

def heading(txt):para(txt,'h2',9)
def step(n,title,txt):para(f'<b>{n}. {title}</b><br/>{txt}',gap=10)
def box(title,txt):
 global y
 p=Paragraph(f'<b>{title}</b><br/>{txt}',styles['body']);_,h=p.wrap(CW-24,H)
 if y-h-24<52:raise RuntimeError(f'box overflow page{page}')
 c.setFillColor(PANEL);c.setStrokeColor(EDGE);c.roundRect(M,y-h-24,CW,h+24,8,fill=1,stroke=1)
 p.drawOn(c,M+12,y-h-12);y-=h+36
def table(headers,rows,widths):
 global y
 data=[[Paragraph('<b>'+escape(t)+'</b>',styles['table']) for t in headers]]
 data += [[Paragraph(t,styles['table']) for t in row] for row in rows]
 t=Table(data,colWidths=widths,hAlign='LEFT')
 t.setStyle(TableStyle([('BACKGROUND',(0,0),(-1,0),HexColor('#333333')),('BACKGROUND',(0,1),(-1,-1),PANEL),('VALIGN',(0,0),(-1,-1),'TOP'),('LEFTPADDING',(0,0),(-1,-1),10),('RIGHTPADDING',(0,0),(-1,-1),10),('TOPPADDING',(0,0),(-1,-1),8),('BOTTOMPADDING',(0,0),(-1,-1),8),('LINEBELOW',(0,0),(-1,-1),.4,EDGE)]))
 _,h=t.wrap(CW,H)
 if y-h<52:raise RuntimeError(f'table overflow page{page} {y} {h}')
 t.drawOn(c,M,y-h);y-=h+14
def new(title,subtitle):
 global y,page
 if page:
  endings.append(y);c.showPage()
 page+=1;c.setFillColor(BG);c.rect(0,0,W,H,fill=1,stroke=0)
 c.setFillColor(MUTED);c.setFont('Segoe',8.5);c.drawString(M,H-29,'FENIX52 2.3.0  /  VOLVO V70 B5252S  /  20.12.2026')
 c.drawString(M,26,'ABS → SRS → двигатель → поток параметров    /    Проверка механизмов')
 c.drawRightString(W-M,26,f'{page} / 3')
 c.setStrokeColor(EDGE);c.line(M,43,W-M,43)
 y=H-59;para(title,'title',9);para(subtitle,'small',18)
 c.bookmarkPage('page'+str(page));c.addOutlineEntry(title,'page'+str(page),0,False)


new('Ошибки двигателя, ABS и SRS','Чтение и стирание · сначала ABS, затем SRS и двигатель')
step(1,'Открыть диагностику','Выключи зажигание. Подключи кабель к USB и OBD. Запусти Fenix52.exe, нажми <b>«Найти кабель»</b>. Выбери <b>«Ошибки двигателя / ABS / SRS» → «Открыть»</b>. Машина стоит, двигатель остановлен.')
step(2,'Прочитать ошибки ABS','Выбери <b>ABS</b>. Выполняй действие слева, затем нажимай кнопку справа.')
table(['Действие с машиной','Кнопка в программе'],[
 ('Поверни ключ в положение <b>0</b>.','<b>«Зажигание 0»</b>'),
 ('Установи переключатель кабеля на <b>7</b>.','<b>«Кабель: положение 7»</b>'),
 ('Поверни ключ в положение <b>II</b>. Двигатель оставь остановленным.','<b>«Зажигание II»</b>'),
 ('Нажми кнопку и дождись результата опроса.','<b>«Начать чтение»</b>'),
 ],[CW*.58,CW*.42])
step(3,'Прочитать ошибки SRS','Нажми <b>«Выбрать другой блок»</b>, выбери <b>SRS</b>. Повтори последовательность <b>«Зажигание 0» → «Кабель: положение 7» → «Зажигание II» → «Начать чтение»</b>, каждый раз выполняя указанное действие перед нажатием.')
step(4,'Прочитать ошибки двигателя','Нажми <b>«Выбрать другой блок»</b>, выбери <b>Двигатель</b>. Последовательность: <b>«Зажигание 0» → «Кабель: положение 3» → «Зажигание II» → «Начать чтение»</b>. Дождись полного цикла кодов.')
heading('Стирание ошибок выбранного блока')
para('После устранения неисправности нажми <b>«Стереть ошибки»</b> один раз. Дождись автоматического перечитывания кодов.<br/><b>SRS.</b> Оставь ключ в положении II. Перед повторным подключением программа сделает паузу 10 секунд.<br/><b>ABS.</b> Заверши диагностику до начала движения. После контрольной поездки снова прочитай коды на стоянке.<br/><b>Двигатель.</b> Повтори чтение после того, как двигатель поработает и ты его заглушишь.')
para('Во время опроса кнопка чтения становится <b>«Остановить»</b>. Для отправки результатов закрой окно ошибок и нажми <b>«Файл сеанса»</b> в главном окне.','small')

new('Поток параметров двигателя','Подключение, запись и просмотр B5252S')
step(1,'Открыть поток','На открытом воздухе поставь машину на ручник, включи нейтраль и выключи зажигание. Если начинаешь с этого режима, подключи USB и OBD и нажми <b>«Найти кабель»</b>. В главном окне выбери <b>«Поток параметров двигателя» → «Открыть»</b>, затем профиль <b>«B5252S»</b>.')
table(['Действие с машиной','Кнопка в программе'],[
 ('При выключенном зажигании поставь переключатель на <b>3</b>.','<b>«Кабель: положение 3»</b>'),
 ('Убедись, что ключ в положении <b>0</b>.','<b>«Зажигание 0»</b>'),
 ('Выжди паузу программы. После появления следующей кнопки включи <b>II</b> и сразу подтверди. Двигатель ещё остановлен.','<b>«Зажигание II»</b>'),
 ('Дождись подтверждения потока. Затем запусти двигатель.','«Теперь можно запустить двигатель»'),
 ],[CW*.58,CW*.42])
step(2,'Записать работу двигателя','Оставь двигатель на холостом ходу на 30 секунд. Подними обороты примерно до 1500 на 15 секунд, затем верни холостой ход на 15 секунд. Повтори с 2000 об/мин. В конце заглуши двигатель и нажми <b>«Стоп»</b>.')
heading('Панель B5252S')
para('Вверху отображаются обороты, скорость, температура ОЖ и воздуха. Под приборами — история за минуту. Вкладки <b>«Обзор»</b>, <b>«Смесь»</b>, <b>«Холостой ход»</b>, <b>«Зажигание»</b> и <b>«Служебные»</b> переключают нижнюю панель. Прокручивается только нижняя панель.')
para('Во вкладке <b>«Ошибки»</b> показаны коды из потока, их значения, сохранённые флаги и флаги условий.','small')
para('Показания меняются с новым кадром. При остановке или потере потока последние значения остаются; состояние связи видно сверху. Для <b>«Неизвестный ЭБУ»</b> вместо приборов отображается текстовая запись.','small')
heading('Отправить результаты')
para('Закрой окно потока. В главном окне нажми <b>«Файл сеанса»</b> и отправь выделенный ZIP. При закрытии приложения ZIP автоматически сохраняется в <b>Logs</b> рядом с EXE.')

new('Проверка механизмов','DTM4 · B5252S · 11 проверок, по одной за запуск')
step(1,'Выбрать механизм','Останови двигатель. Поставь машину на ручник, коробку на нейтраль. Подключи USB, нажми <b>«Найти кабель»</b>. Выбери <b>«Проверка механизмов» → «Открыть»</b>. Выбери узел в списке.')
table(['Действие','Подтверждение'],[
 ('Поверни ключ в положение 0.','<b>«Зажигание 0»</b>'),
 ('Поставь переключатель на 3 и подключи кабель к OBD.','<b>«Кабель: положение 3»</b>'),
 ('Включи зажигание II. Двигатель оставь выключенным.','<b>«Зажигание II»</b>')
 ],[CW*.58,CW*.42])
step(2,'Запустить проверку','Убери инструмент и руки от вентилятора и ремней. Исключи огонь и искры. Нажми <b>«Запустить проверку»</b> один раз. Следи за узлом в течение 3 секунд после команды.')
table(['Механизм','Код в списке','Что проверить'],[
 ('Клапан холостого хода','2-2-3','Слышно ли срабатывание возле дросселя.'),
 ('Вентилятор радиатора','5-1-4 / 5-1-5','Запуск на малой / высокой скорости.'),
 ('Реле кондиционера / главное реле','3-4-2 / 2-2-2','Щелчок выбранного реле.'),
 ('Реле бензонасоса','3-4-3','Щелчок реле и гул насоса у бака.'),
 ('Форсунки цилиндров 1–5','1-1-5, 1-2-5, 1-3-5, 1-4-5, 1-5-5','Щелчок выбранной форсунки. Возможна подача бензина в цилиндр. Не повторяй впрыск подряд.')
 ],[CW*.31,CW*.24,CW*.45])
box('Если сработал другой узел, появилась течь или запах бензина','Сразу поверни ключ в положение 0. Кнопка «Остановить» прерывает обмен, но уже переданная команда может продолжить действовать.')
step(3,'Отметить результат','Выключи зажигание. Нажми <b>«Есть отклик»</b> или <b>«Нет отклика»</b>, если удалось оценить срабатывание. Для другого узла нажми <b>«Сменить проверку»</b> и повтори подготовку.')
step(4,'Передать запись','Закрой окно и нажми <b>«Файл сеанса»</b> в главном окне. Отправь выделенный ZIP.')
endings.append(y);c.save()
(ROOT/'guide-build.json').write_text(json.dumps(dict(pages=page,bottom_positions=endings,pdf=str(DEST),version='2.3.0'),ensure_ascii=False,indent=2),encoding='utf-8')
print(DEST)
print('Pages:',page,'bottoms:',endings)
