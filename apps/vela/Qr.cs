// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Vela {
// QR, versione 4-L in modalità byte. 80 parole dati e 20 di correzione.
public static class Qr {
    const int N=33;
    static int Multiply(int a,int b){
        int n=0;
        for(;b>0;b>>=1){if((b&1)!=0)n^=a;a<<=1;if(a>255)a^=0x11d;}
        return n;
    }
    static void Push(List<int> bits,int v,int count){for(int i=count-1;i>=0;i--)bits.Add((v>>i)&1);}
    public static int[,] Matrix(string url){
        var bytes=Encoding.ASCII.GetBytes(url);
        if(bytes.Length>78)throw new ArgumentException();
        var bits=new List<int>(); Push(bits,4,4);Push(bits,bytes.Length,8);
        foreach(byte b in bytes)Push(bits,b,8);
        Push(bits,0,4);
        for(int i=0;bits.Count<640;i++)Push(bits,i%2==0?236:17,8);
        var gen=new int[21];gen[0]=1;int root=1;
        for(int i=0;i<20;i++){
            for(int j=i+1;j>0;j--)gen[j]^=Multiply(gen[j-1],root);
            root=Multiply(root,2);
        }
        int[] data=new int[100];
        for(int i=0;i<640;i++)data[i/8]|=bits[i]<<(7-i%8);
        for(int i=0;i<80;i++){
            int q=data[i];for(int j=0;j<=20;j++)data[i+j]^=Multiply(gen[j],q);
        }
        for(int i=80;i<100;i++)Push(bits,data[i],8);
        var m=new int[N,N];
        for(int y=0;y<N;y++)for(int x=0;x<N;x++)m[x,y]=-1;
        for(int k=0;k<3;k++){
            int cx=k==1?N-4:3, cy=k==2?N-4:3;
            for(int x=0;x<N;x++)for(int y=0;y<N;y++){
                int r=Math.Max(Math.Abs(x-cx),Math.Abs(y-cy));
                if(r<=4)m[x,y]=(r==2||r==4)?0:1;
            }
        }
        for(int x=24;x<=28;x++)for(int y=24;y<=28;y++)m[x,y]=Math.Max(Math.Abs(x-26),Math.Abs(y-26))==1?0:1;
        for(int i=8;i<N-8;i++)m[i,6]=m[6,i]=1-i%2;
        const int format=0x77c4; // L, maschera 0
        for(int i=0;i<15;i++){
            int v=(format>>i)&1;
            m[8,i<6?i:i<8?i+1:N-15+i]=v;
            m[i<8?N-1-i:i==8?7:14-i,8]=v;
        }
        m[8,N-8]=1;
        int pos=0;bool up=true;
        for(int x=N-1;x>0;x-=2){
            if(x==6)x--;
            for(int p=0;p<N;p++){
                int y=up?N-1-p:p;
                for(int j=x;j>=x-1;j--)if(m[j,y]<0){
                    int b=pos<bits.Count?bits[pos++]:0;
                    m[j,y]=b^((j+y)%2==0?1:0);
                }
            }
            up=!up;
        }
        return m;
    }
    public static BitmapSource Image(string url){
        var m=Matrix(url);int n=(N+8)*8;
        var pixels=new byte[n*n];
        for(int y=0;y<n;y++)for(int x=0;x<n;x++){
            int a=x/8-4,b=y/8-4;
            pixels[y*n+x]=(byte)(a>=0&&b>=0&&a<N&&b<N&&m[a,b]==1?12:255);
        }
        var image=BitmapSource.Create(n,n,96,96,PixelFormats.Gray8,null,pixels,n);
        image.Freeze(); return image;
    }
}
}
