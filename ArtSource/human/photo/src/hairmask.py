import sys, numpy as np, cv2
def person(im):  # 背景（明るい灰色）以外
    H,W=im.shape[:2]; m=np.full((H,W),cv2.GC_PR_FGD,np.uint8); m[:H//40]=cv2.GC_BGD; b=W//50; hsv=cv2.cvtColor(im,cv2.COLOR_BGR2HSV)
    bgc=np.median(im[:H//20].reshape(-1,3),0); d=np.abs(im.astype(float)-cv2.GaussianBlur(np.tile(np.linspace(0,1,H)[:,None,None],(1,W,3)).astype(np.float32)*0+bgc.astype(np.float32),(1,1),0)).sum(-1)
    m[d<45]=cv2.GC_PR_BGD; m[d>200]=cv2.GC_FGD; m[:H//50]=cv2.GC_BGD
    a,c=np.zeros((1,65)),np.zeros((1,65)); cv2.grabCut(im,m,None,a,c,4,cv2.GC_INIT_WITH_MASK); return (m==1)|(m==3)
def hair(im,p=None):
    p=person(im) if p is None else p; y=cv2.cvtColor(im,cv2.COLOR_BGR2YCrCb).astype(int); b=im.astype(int)
    k=p&(y[...,0]<72)&(b[...,0]-b[...,2]<34)&(b[...,2]-b[...,0]<26); k=cv2.morphologyEx(k.astype(np.uint8),cv2.MORPH_OPEN,np.ones((3,3))); k=cv2.morphologyEx(k,cv2.MORPH_CLOSE,np.ones((9,9)))
    n,l,s,c=cv2.connectedComponentsWithStats(k); t=[(s[i,4],i) for i in range(1,n) if s[i,1]<im.shape[0]*.35]; j=max(t)[1]; o=l==j
    # 眉など中の穴はそのまま
    return o,p
if __name__=='__main__':
    for f in sys.argv[1:]:
        im=cv2.imread(f); h,p=hair(im); o=im.copy(); o[p&~h]=o[p&~h]*.5+np.array([0,90,0]); o[h]=o[h]*.5+np.array([0,0,120]); cv2.imwrite('hm_'+f.split('/')[-1],o)
