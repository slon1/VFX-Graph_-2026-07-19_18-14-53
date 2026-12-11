import sys, numpy as np
import sim, fastfield, stats7
from scipy.spatial import cKDTree
# args: name seed T_end texel Rw KS EMA TF WP G0 SHIFT
name=sys.argv[1]; seed=int(sys.argv[2]); T_end=float(sys.argv[3]); TC=float(sys.argv[4]); Rw=float(sys.argv[5]); KS=int(sys.argv[6]); EMA=float(sys.argv[7])
TF=float(sys.argv[8]); WP=float(sys.argv[9]); G0=float(sys.argv[10]); SHIFT=int(sys.argv[11])
PUPD=int(sys.argv[12]) if len(sys.argv)>12 else 1
PRR=int(sys.argv[13]) if len(sys.argv)>13 else 1
SELFMODE=int(sys.argv[14]) if len(sys.argv)>14 else 0
EXACT=int(sys.argv[15]) if len(sys.argv)>15 else 0
fld=fastfield.Field(TC,TC)
rngs=np.random.default_rng(777+seed); rng=np.random.default_rng(1000+seed); _prev={'F':None}
def near_sep(P,H,Tm):
    n=len(P); q=np.mod(P-sim.ORG,sim.W); tree=cKDTree(q,boxsize=sim.W)
    cnt=np.array([len(x)-1 for x in tree.query_ball_point(q,sim.R)],float)
    pr=tree.query_pairs(Rw,output_type='ndarray')
    if len(pr)==0: return np.zeros((n,2))
    i=np.r_[pr[:,0],pr[:,1]]; j=np.r_[pr[:,1],pr[:,0]]
    d=P[j]-P[i]; d=d-sim.W*np.round(d/sim.W); r2=(d**2).sum(1); k=r2>=1e-6
    i,j,d,r2=i[k],j[k],d[k],r2[k]
    mul=np.where(Tm[i]==Tm[j],1.0,sim.INTER); c=(-d/(r2[:,None]+sim.EPS))*mul[:,None]
    if KS>0:
        u=rngs.random(len(i)); order=np.lexsort((u,i)); i,j,c=i[order],j[order],c[order]
        starts=np.r_[0,np.nonzero(np.diff(i))[0]+1]; sizes=np.diff(np.r_[starts,len(i)]); grp=np.repeat(np.arange(len(starts)),sizes)
        rank=np.arange(len(i))-starts[grp]; ni=sizes[grp]
        keep=rank<KS; scale=ni/np.minimum(KS,ni); i,c,scale=i[keep],c[keep],scale[keep]; c=c*scale[:,None]
    s=np.zeros((n,2)); np.add.at(s,i,c)
    F=s/np.maximum(cnt,1)[:,None]*sim.WS
    if EMA<1.0:
        if _prev['F'] is not None: F=EMA*F+(1-EMA)*_prev['F']
        _prev['F']=F
    return F
if TF>0:
    GF=int(round(90/TF))
_grid={'gx':None,'gz':None}
def pbuild(P,Tm):
    n=len(P); u=(P-sim.ORG)/TF; i0=np.floor(u).astype(int); f=u-i0
    cw=[(1-f[:,0])*(1-f[:,1]), f[:,0]*(1-f[:,1]), (1-f[:,0])*f[:,1], f[:,0]*f[:,1]]; cd=[(0,0),(1,0),(0,1),(1,1)]
    rho=np.zeros((2,GF*GF))
    for w,(dx,dz) in zip(cw,cd):
        idx=((i0[:,0]+dx)%GF)*GF+((i0[:,1]+dz)%GF)
        for a in range(2):
            m=Tm==a; rho[a]+=np.bincount(idx[m],w[m],GF*GF)
    rho=rho.reshape(2,GF,GF)/(TF*TF)
    rw=np.stack([rho[0]+sim.INTER*rho[1], rho[1]+sim.INTER*rho[0]])
    _grid['gx']=(np.roll(rw,-1,axis=1)-np.roll(rw,1,axis=1))/(2*TF); _grid['gz']=(np.roll(rw,-1,axis=2)-np.roll(rw,1,axis=2))/(2*TF)
def pressure(P,H,Tm):
    n=len(P); u=(P-sim.ORG)/TF; i0=np.floor(u).astype(int); f=u-i0
    cw=[(1-f[:,0])*(1-f[:,1]), f[:,0]*(1-f[:,1]), (1-f[:,0])*f[:,1], f[:,0]*f[:,1]]; cd=[(0,0),(1,0),(0,1),(1,1)]
    gx,gz=_grid['gx'],_grid['gz']; g=np.zeros((n,2))
    for w,(dx,dz) in zip(cw,cd):
        ix=(i0[:,0]+dx)%GF; iz=(i0[:,1]+dz)%GF
        g[:,0]+=w*gx[Tm,ix,iz]; g[:,1]+=w*gz[Tm,ix,iz]
    if SELFMODE==0:
        Wd={(0,0):cw[0],(1,0):cw[1],(0,1):cw[2],(1,1):cw[3]}
        def rs(i,j): return Wd.get((i,j),np.zeros(n))/(TF*TF)
        s=np.zeros((n,2))
        for w,(a,b) in zip(cw,cd):
            s[:,0]+=w*(rs(a+1,b)-rs(a-1,b))/(2*TF); s[:,1]+=w*(rs(a,b+1)-rs(a,b-1))/(2*TF)
        g-=s
    mag=np.linalg.norm(g,axis=1,keepdims=True)
    return -WP*g/(mag+G0)
P,H,Tm=sim.init(seed); dt=1/60; turn={'w9':[],'w14':[]}
for st in range(int(T_end*60)):
    sc=rng.random(2)*TC if SHIFT else np.zeros(2); sf=rng.random(2)*TF if (SHIFT and TF>0) else np.zeros(2)
    F=sim.force_exact(P,H,Tm) if EXACT else fld.force(sim.wrap(P+sc),H,Tm)
    if Rw>0: F=F+near_sep(P,H,Tm)
    if TF>0:
        if st%PUPD==0: pbuild(sim.wrap(P+sf),Tm)
        Fp=pressure(sim.wrap(P+sf),H,Tm)
        if PRR>1:
            if 'perm' not in globals(): perm=np.random.default_rng(5).permutation(len(P)); Fhold=Fp.copy()
            upd=((perm+st)%PRR==0); Fhold=np.where(upd[:,None],Fp,Fhold); Fp=Fhold
        F=F+Fp
    Hn=sim.step_heading(P,H,F,dt); ang=np.arccos(np.clip((H*Hn).sum(1),-1,1))
    if 540<=st<600: turn['w9'].append(float(np.mean(ang)))
    if 840<=st<900: turn['w14'].append(float(np.mean(ang)))
    H=Hn; P=sim.wrap(P+H*sim.CRUISE*dt)
np.savez('pos_%s_%d.npz'%(name,seed),P=P,H=H,Tm=Tm)
m=stats7.stats(P,H,Tm); m['turn9']=float(np.mean(turn['w9'])) if turn['w9'] else float('nan'); m['turn14']=float(np.mean(turn['w14'])) if turn['w14'] else float('nan')
print(name,seed,' '.join('%s=%.4f'%(k,v) for k,v in m.items()),flush=True)
