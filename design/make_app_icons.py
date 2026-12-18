"""Generate Gillet launcher, notification and preview artwork. Requires Pillow."""
from pathlib import Path
from PIL import Image, ImageDraw

root = Path(__file__).resolve().parents[1]
app = root / 'src/Gillet.App'
res = app / 'Resources'
palettes = {
    'gillet': ('#191919', '#FFFFFF', '#FF6B00'),
    'stock': ('#FF6B00', '#FFFFFF', '#191919'),
    'bubble': ('#2147AA', '#FFFFFF', '#64E8FF'),
    'dots': ('#00594C', '#FFFFFF', '#A6F874'),
    'forum': ('#462477', '#FFFFFF', '#FF86BF'),
    'light': ('#FFF2E6', '#191919', '#FF6B00'),
}
# Two pieces of a chat bubble separated by a diagonal blade and its bevel.
parts = [
    (1, [(15,36),(16,29),(20,23),(27,19),(34,18),(79,18),(15,65)]),
    (1, [(23,77),(85,32),(85,57),(84,63),(80,69),(74,73),(67,74),(43,74),(23,86)]),
    (2, [(10,75),(67,33),(83,33),(26,75)]),
    (1, [(26,75),(83,33),(77,41),(32,75)]),
]


def render(size, scale=1, shape=None, mono=False):
    side = size * 4
    image = Image.new('RGBA', (side, side))
    draw = ImageDraw.Draw(image)
    if shape:
        draw.rounded_rectangle((0, 0, side-1, side-1), side * (.5 if shape == 'round' else .24), colors[0])
    for index, points in parts:
        draw.polygon([(side*(.5+scale*(x-50)/100), side*(.5+scale*(y-50)/100)) for x,y in points],
                     'white' if mono else colors[index])
    return image.resize((size,size), Image.Resampling.LANCZOS)


def save(image, folder, name):
    folder.mkdir(parents=True, exist_ok=True)
    image.save(folder / (name + '.png'), optimize=True)


backgrounds = ["<resources>"]
for key, colors in palettes.items():
    name = 'appicon' if key == 'gillet' else 'appicon_' + key
    save(render(192, shape='square'), app/'UiAssets/AppIcon', key)
    for density, size in zip(['mdpi','hdpi','xhdpi','xxhdpi','xxxhdpi'], [48,72,96,144,192]):
        folder = res / ('mipmap-' + density)
        save(render(size, shape='square'), folder, name)
        save(render(size, .82, 'round'), folder, name+'_round')
        if key == 'gillet':
            save(render(size//2, mono=True), res/('drawable-'+density), 'ic_stat_message')
    save(render(432, .58), res/'drawable-xxxhdpi', name+'_foreground')
    backgrounds.append(f'    <color name="{name}_background">{colors[0]}</color>')
    for suffix in ['', '_round']:
        (res/'mipmap-anydpi-v26'/(name+suffix+'.xml')).write_text(f'''<adaptive-icon xmlns:android="http://schemas.android.com/apk/res/android">
    <background android:drawable="@color/{name}_background" />
    <foreground android:drawable="@drawable/{name}_foreground" />
    <monochrome android:drawable="@drawable/appicon_monochrome" />
</adaptive-icon>
''')
    if key == 'gillet':
        save(render(432, .58, mono=True), res/'drawable-xxxhdpi', 'appicon_monochrome')
        save(render(432, .58), res/'drawable-nodpi', 'splash_logo')
        svg = ['<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 100">',
               f'<rect width="100" height="100" rx="24" fill="{colors[0]}"/>']
        for index, points in parts:
            coords = ' '.join(f'{x},{y}' for x,y in points)
            svg.append(f'<polygon fill="{colors[index]}" points="{coords}"/>')
        (root/'design/gillet-icon.svg').write_text('\n'.join(svg+['</svg>','']))

(res/'values/appicon_background.xml').write_text('\n'.join(backgrounds + ['</resources>', '']))
