"""Canonical stable ID, display names, seating mode and approximate clearance radius (mm)."""
# Modes 0 notch/rim, 1 backed by liquid surface, 2 sunken, 3 stalk,
# 4 bridge, 5 plate. The rightmost number is a footprint rather than a collision mesh.
rows=[
("黄柠檬","Lemon wheel",0,15),("青柠","Lime wheel",0,14),("甜橙","Orange wheel",0,16),
("血橙","Blood orange",0,16),("红西柚","Ruby grapefruit",0,17),("黄西柚","Pomelo",0,17),
("半月黄柠檬","Lemon crescent",0,14),("半月青柠","Lime crescent",0,12),
("半月甜橙","Orange crescent",0,15),("半月血橙","Scarlet crescent",0,15),
("半月红西柚","Ruby crescent",0,16),("半月黄西柚","Pomelo crescent",0,16),
("柠檬卷","Lemon twist",0,18),("橙皮卷","Orange twist",0,18),("青柠卷","Lime twist",0,16),
("螺旋果皮","Citrus spiral",0,13),("宽橙皮","Orange zest",1,21),("打结果皮","Zest bow",0,22),
("草莓","Strawberry",0,15),("半颗草莓","Strawberry half",0,14),("蓝莓","Blueberries",1,13),
("树莓","Raspberry",1,10),("黑莓","Blackberry",1,10),("樱桃","Morello",2,10),
("葡萄","Grapes",0,14),("荔枝","Lychee",2,11),("菠萝","Pineapple",0,19),
("猕猴桃","Kiwi",0,13),("西瓜","Watermelon",0,16),("杨桃","Star fruit",0,14),
("薄荷","Spearmint",3,11),("迷迭香","Rosemary",3,8),("罗勒","Basil",3,12),
("百里香","Thyme",3,8),("薰衣草","Lavender",3,8),("香茅","Lemongrass",3,8),
("玫瑰花瓣","Rose petals",1,14),("樱花","Sakura",1,12),("三色堇","Pansy",1,14),
("兰花","Orchid",0,19),("雏菊","Daisy",1,13),("洛神花","Roselle",0,14),
("青橄榄","Green olive",2,10),("黑橄榄","Black olive",2,9),("鸡尾酒洋葱","Pearl onion",2,9),
("肉桂棒","Cinnamon",3,7),("八角","Star anise",1,13),("咖啡豆","Coffee beans",1,13),
("纸伞","Parasol",3,12),("竹签","Bamboo knot",4,5),("金属酒签","Brass pick",4,5),
("珍珠酒签","Pearl pick",4,5),("直吸管","Paper straw",3,5),("弯吸管","Bendy straw",3,5),
("玻璃吸管","Glass straw",3,5),("装饰搅拌棒","Swizzle",3,6),
("海盐","Sea salt",5,0),("砂糖","Sugar",5,0),("辣椒盐","Chilli salt",5,0),("可可粉","Cocoa",5,0)]
mint={18:'red-strawberry',19:'strawberry-half',21:'red-raspberry',26:'pineapple-slice',42:'green-olive'}
