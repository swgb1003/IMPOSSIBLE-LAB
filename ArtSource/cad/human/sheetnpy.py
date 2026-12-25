import numpy as np, sys
from PIL import Image
o=[]
for n in sys.argv[2:]:
    a=np.load(f'out/bake/{n}.npy'); r=a[...,:3]; m=a[...,3]>0
    if n.endswith(('pos','rest')): lo,hi=r[m].min(0),r[m].max(0); r=(r-lo)/(hi-lo)
    r=np.where(m[...,None],r,.2); im=Image.fromarray((np.clip(r,0,1)*255).astype(np.uint8)).resize((640,640)); o.append(np.array(im)); print(n,'塗れた割合',round(float(m.mean()),3))
Image.fromarray(np.concatenate(o,1)).save(sys.argv[1])
