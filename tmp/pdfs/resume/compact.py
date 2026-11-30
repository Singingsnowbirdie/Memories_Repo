import pymupdf as f
from pathlib import Path
path=Path('output/pdf/Резюме Елена Славина — блоки.pdf')
d=f.open(path); src=f.open('output/Резюме Елена Славина.pdf')
# Remove only the old experience heading/company and the trailing experience bullet.
d[2].add_redact_annot(f.Rect(65,405,545,510),fill=(1,1,1)); d[2].apply_redactions()
d[4].add_redact_annot(f.Rect(180,70,545,94),fill=(1,1,1)); d[4].apply_redactions()
d.delete_page(3); p=d.new_page(pno=3,width=612,height=792)
p.insert_font(fontname='AR',fontfile='C:/Windows/Fonts/arial.ttf'); p.insert_font(fontname='AB',fontfile='C:/Windows/Fonts/arialbd.ttf')
font=f.Font(fontfile='C:/Windows/Fonts/arial.ttf')
def text(x,y,s,size=11.5,bold=False): p.insert_text((x,y),s,fontname='AB' if bold else 'AR',fontsize=size)
text(72,90,'Опыт работы',22,True); p.draw_line((72,102),(540,102),color=(.88,.88,.88),width=.5)
y=128
blocks=[
('[DarkMara GS] | [Unity Developer] | [2025-2026]',[
'Разработка Homefall - пошаговой тактической RPG для PC',
'Реализация мирных и боевых геймплейных механик',
'Реализация игрового UI','Система локализации','Системный гейм-дизайн',
'Создание инструментария для гейм- и левел-дизайнеров (нодовые редакторы диалогов, квестов, предметов, контейнеров и т.д.)']),
('[Dreams Quest] | [Unity Developer] | [2022-2025]',[
'Разработка мобильной RPG игры на Unity (C#)',
'Реализация геймплейных механик, UI, Core','Системный гейм-дизайн',
'Создание инструментария для гейм-дизайнеров (редакторы диалогов, квестов, предметов и контейнеров)',
'Оптимизация производительности под Android/iOS']),
('[Vanaheim Team] | [Unity Developer] | [2021-2022]',[
'Разработка мобильной пошаговой стратегии на Unity (C#)',
'Реализация геймплейных механик, UI, AI, система локализации',
'Ссылка на игру в Steam']),
('[Фриланс, инди-разработка] | [Unity Developer] | [2019-2020]',[
'Разработка игр от идеи до реализации на Unity (C#)',
'Публикация в Google-Play','Интеграция SDK','Поддержка и обновление'])]
for title,items in blocks:
 text(72,y,title,11.5,True); y+=23
 for s in items:
  start=y; lines=[]; line=''
  for word in s.split():
   trial=(line+' '+word).strip()
   if font.text_length(trial,fontsize=11.5)>449: lines.append(line); line=word
   else: line=trial
  lines.append(line)
  text(73,y,'•')
  for line in lines: text(87,y,line); y+=15
  if s=='Ссылка на игру в Steam':
   p.insert_link({'kind':f.LINK_URI,'from':f.Rect(87,start-12,245,start+3),'uri':src[2].get_links()[0]['uri']})
  y+=4
 y+=12
assert y<735,y
text(27,762,'Елена Славина',7); text(580,762,'4',7)
new=path.with_suffix('.tmp.pdf'); d.save(new,garbage=4,deflate=True); d.close(); new.replace(path)
check=f.open(path)
for n in [2,3,4]: check[n].get_pixmap(matrix=f.Matrix(1.4,1.4)).save(f'tmp/pdfs/resume/compact-{n+1}.png')
assert all(s in check[3].get_text() for s in ['Опыт работы','DarkMara','Dreams Quest','Vanaheim','Поддержка и обновление'])
assert 'Опыт работы' not in check[2].get_text()
assert 'Поддержка и обновление' not in check[4].get_text()
print('Verified. Last baseline:',y,'Pages:',len(check))
