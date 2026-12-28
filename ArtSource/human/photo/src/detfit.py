# 細かい写真（front.png）を、決まった顔に合わせる（表情と向きだけ）
import numpy as np, cv2
from mvfit import *
lm=np.load('../gnm/w/lmd.npz'); d=np.load('mv.npz'); EB=lm['EB']; idx=lm['idx']; im=cv2.imread('../sd/front.png'); H,W=im.shape[:2]
import mvfit; keep=mvfit.V0.copy(); mvfit.V0=d['neutral']
be,ex,P=fit([(lm['l0'].astype(float),lm['w0'].astype(float)/lm['w0'].mean())],[(W,H)],EB=EB,idx=idx,sid=.35)
X=d['neutral']+np.tensordot(ex[0],EB,1)+np.tensordot(be,IB,1); np.savez('mvd.npz',R=P[0][0],t=P[0][1],f=P[0][2],wh=np.array([W,H]),expr=X)
