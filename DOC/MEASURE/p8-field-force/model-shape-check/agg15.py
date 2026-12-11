import re,sys,collections,numpy as np
from scipy.spatial import cKDTree
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
d=collections.defaultdict(list)
for l in open('res15.txt'):
    m=re.match(r'(\S+) (\d+) (.*)',l)
    if not m or 'turn9' not in l: continue
    kv=dict(x.split('=') for x in m.group(3).split()); d[m.group(1)].append((int(m.group(2)),{k:float(v) for k,v in kv.items()}))
def beh(P,H,Tm):
    q=np.mod(P+45,90); tree=cKDTree(q,boxsize=90); nb=tree.query_ball_point(q,3.0)
    c=0;fo=0;tot=0
    for i,l in enumerate(nb):
        l=[j for j in l if j!=i]; f=sum(1 for j in l if Tm[j]!=Tm[i]); c+= f>0; fo+=f; tot+=len(l)
    pr=tree.query_pairs(3.0,output_type='ndarray'); pr=pr[Tm[pr[:,0]]==Tm[pr[:,1]]]
    n=len(P); g=coo_matrix((np.ones(len(pr)),(pr[:,0],pr[:,1])),shape=(n,n)); _,lab=connected_components(g,directed=False)
    sizes=np.bincount(lab)
    return 100*c/n,100*fo/max(tot,1),int((sizes>=30).sum()),int(np.sum(sizes[lab]<5))
names=sys.argv[1:] or ['d_base','d_rr2','d_upd2','d_upd2ns','x_exact','s_k8e','s_k16e']
print('%-10s %2s %6s %6s %6s %6s %6s %7s %7s %6s %7s %6s %6s'%('вариант','n','width','nn','stack','cells','rho','turn9','turn14','cont%','enemy%','flocks','loose'))
for k in names:
    r=d.get(k,[])
    if not r: continue
    g=lambda m: np.nanmean([x[1][m] for x in r])
    b=np.array([beh(*(lambda z:(z['P'],z['H'],z['Tm']))(np.load('pos_%s_%d.npz'%(k,x[0])))) for x in r])
    print('%-10s %2d %6.3f %6.3f %6.3f %6.0f %6.2f %7.4f %7.4f %6.2f %7.3f %6.1f %6.0f'%(k,len(r),g('widthMed'),g('nnMed'),g('stack'),g('cells'),g('rho'),g('turn9'),g('turn14'),b[:,0].mean(),b[:,1].mean(),b[:,2].mean(),b[:,3].mean()))
