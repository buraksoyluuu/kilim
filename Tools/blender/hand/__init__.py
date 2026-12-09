"""El yapımı odalar: HAND[fonksiyon adı] = Blender kurucu. rooms_blender.py bu kayıttakileri otomatik dönüşüm yerine kullanır."""
from . import lib, shells, nine, bag, yayla, konak, koy, kap, bonus

HAND = {
    'shell_indoor': shells.shell_indoor,
    'shell_outdoor': lambda **kw: shells.shell_outdoor(
        ground_=kw.get('ground', ('grass', '#8DB255', '#5E8A36', '#C9D98A')), back=kw.get('back', 'hills'), edge=kw.get('edge', '#7A5534'),
        fence_=kw.get('fence', False), backwall=kw.get('backwall'), path=kw.get('path'), trees=kw.get('trees', True), balloons=kw.get('balloons', False)),
}


def register(mod):
    for k, v in mod.PROPS.items():
        HAND[k] = v


for _m in (nine, bag, yayla, konak, koy, kap, bonus):
    register(_m)
