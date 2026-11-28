from PIL import Image, ImageDraw, ImageFont
import os

BASE = os.path.dirname(os.path.abspath(__file__))
lado = 256
img = Image.new('RGBA', (lado, lado), (0, 0, 0, 0))
d = ImageDraw.Draw(img)
# quadrado arredondado escuro
d.rounded_rectangle((8, 8, lado - 8, lado - 8), radius=56, fill=(28, 28, 28, 255),
                    outline=(235, 235, 235, 255), width=8)
# "T" branco
try:
    fonte = ImageFont.truetype(r'C:\Windows\Fonts\segoeuib.ttf', 150)
except Exception:
    fonte = ImageFont.load_default()
caixa = d.textbbox((0, 0), 'T', font=fonte)
w, h = caixa[2] - caixa[0], caixa[3] - caixa[1]
d.text(((lado - w) / 2 - caixa[0], (lado - h) / 2 - caixa[1] - 10), 'T', font=fonte, fill=(255, 255, 255, 255))
# risco grosso embaixo: a "traducao por cima" do print
d.rounded_rectangle((60, 196, lado - 60, 216), radius=10, fill=(255, 255, 255, 235))
img.save(os.path.join(BASE, 'icone.ico'), sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (256, 256)])
print('icone.ico', os.path.getsize(os.path.join(BASE, 'icone.ico')), 'bytes')
