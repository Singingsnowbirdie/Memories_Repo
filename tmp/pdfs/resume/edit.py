import pymupdf as f
from pathlib import Path
src=f.open('output/Резюме Елена Славина.pdf'); out=f.open()
regular='C:/Windows/Fonts/arial.ttf'; bold='C:/Windows/Fonts/arialbd.ttf'
def page():
 p=out.new_page(width=612,height=792); p.insert_font(fontname='AR',fontfile=regular); p.insert_font(fontname='AB',fontfile=bold); return p
def txt(p,x,y,s,size=12,b=False): p.insert_text((x,y),s,fontname='AB' if b else 'AR',fontsize=size)
def piece(p,n,clip,x,y):
 r=f.Rect(clip); p.show_pdf_page(f.Rect(x,y,x+r.width,y+r.height),src,n,clip=r)
def rule(p,y): p.draw_line((72,y),(540,y),color=(.88,.88,.88),width=.5)
def link(p,r,uri): p.insert_link({'kind':f.LINK_URI,'from':f.Rect(r),'uri':uri})
p=page(); piece(p,0,(70,70,542,335),70,70)
piece(p,0,(72,355,154,465),72,354)
txt(p,180,371,'Unity Developer / Технический дизайнер',12,True)
piece(p,0,(229,387,535,495),180,382)
txt(p,72,488,'01.04.1985',11)
rule(p,505); txt(p,72,530,'Контакты',17,True)
txt(p,72,553,'+7 (904) 333-36-02'); txt(p,300,553,'kirin2012@yandex.ru')
txt(p,72,576,'Россия, Санкт-Петербург'); txt(p,300,576,'LinkedIn  ·  GitHub')
link(p,(300,540,440,557),'mailto:kirin2012@yandex.ru')
link(p,(300,563,350,579),src[1].get_links()[0]['uri']); link(p,(365,563,412,579),src[1].get_links()[1]['uri'])
rule(p,593); txt(p,72,618,'Языки',17,True); txt(p,300,618,'Формат работы',17,True)
txt(p,72,642,'Русский'); txt(p,72,663,'Английский — B2')
txt(p,300,642,'Удаленный'); txt(p,300,663,'Офис или гибрид'); txt(p,300,684,'Россия, Санкт-Петербург',11)
rule(p,700); txt(p,72,722,'Рекомендации',13,True); txt(p,235,722,'Предоставляются по запросу',11)
p=page(); piece(p,0,(187,526,541,688),72,72); piece(p,1,(187,70,541,275),72,244)
p=page(); piece(p,1,(187,290,541,718),72,72)
for n in range(2,5):
 p=page(); piece(p,n,(0,0,612,744),0,0)
 for l in src[n].get_links():
  if l.get('uri'): link(p,l['from'],l['uri'])
for i,p in enumerate(out):
 txt(p,27,762,'Елена Славина',7); txt(p,580,762,str(i+1),7)
path='output/pdf/Резюме Елена Славина — блоки.pdf'; out.save(path,garbage=4,deflate=True)
check=f.open(path)
for i,p in enumerate(check): p.get_pixmap(matrix=f.Matrix(1.2,1.2)).save(f'tmp/pdfs/resume/final-{i+1}.png')
print(path, len(check),'pages')
