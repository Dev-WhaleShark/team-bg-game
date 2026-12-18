using UnityEngine;

namespace CheeseStorm
{
    static class Village
    {
        const int Metal = 0x23475A, Iron = 0x385D69, Ivory = 0xFFF2D5, Red = 0xEC4D39;
        const int Wood = 0x9D4933, Pine = 0x147963, Grass = 0x79BD75, Brass = 0xFFBF44;

        public static ToyMesh Bench()
        {
            var m = new ToyMesh();
            foreach (int s in new[]{-1,1})
            {
                float x = s * 1.48f;
                m.Box(Metal, x, .34f, .36f, .14f, .68f, .16f, .028f, -5);
                m.Box(Metal, x, .34f, -.36f, .14f, .68f, .16f, .028f, 5);
                m.Box(Iron, x, .63f, 0, .2f, .14f, 1.22f);
                m.Box(Metal, x, 1.10f, .48f, .16f, 1.16f, .14f, .02f, 7);
                m.Box(Iron, x, .86f, -.29f, .12f, .49f, .13f);
                m.Box(Metal, x, 1.06f, 0, .17f, .11f, .85f);
            }
            for (int j = 0; j < 4; ++j)
                m.Box(j % 2 == 0 ? Red : 0xFF6A4C, 0, .71f, -.47f + .265f * j, 3.98f, .16f, .239f, .033f);
            for (int j = 0; j < 3; ++j)
            {
                m.Box(j == 2 ? 0xFF6043 : Red, 0, 1.025f + .272f * j, .35f + .035f * j, 4.06f, .242f, .15f, .032f, 7);
                foreach (int s in new[]{-1,1})
                    m.Post(Brass, s * 1.48f, 1.025f + .272f * j, .266f + .035f * j, .047f, .047f, .033f, 8, 97);
            }
            return m;
        }

        public static ToyMesh BusStop()
        {
            var m = new ToyMesh();
            m.Post(Metal, 0, .15f, 0, .32f, .25f, .3f);
            m.Post(Iron, 0, 1.42f, 0, .107f, .091f, 2.65f);
            m.Post(Brass, 0, 1.09f, 0, .119f, .119f, .23f);
            m.Box(Metal, 0, 1.75f, -.109f, .73f, .9f, .15f, .05f);
            m.Box(Ivory, 0, 1.75f, -.195f, .6f, .74f, .035f);
            for(int i=0;i<4;i++) m.Box(i==0? Red : 0x70A6A8, -.022f, 1.96f - i * .13f, -.22f, .41f, .046f, .02f);
            m.Post(Metal, 0, 2.9f, 0, .8f, .8f, .19f, 24, 90);
            m.Post(Ivory, 0, 2.9f, -.105f, .697f, .697f, .04f, 24, 90);
            m.Box(Red, 0, 2.91f, -.15f, .81f, .77f, .095f);
            m.Box(Metal, 0, 3.003f, -.215f, .69f, .317f, .04f);
            for (int j=-1;j<=1;j+=2)
            {
                m.Box(Metal, j*.252f, 2.48f, -.164f, .14f, .22f, .071f);
                m.Ball(Ivory,j*.264f,2.663f,-.214f,.108f,.108f,.066f);
            }
            return m;
        }

        public static ToyMesh Lamp()
        {
            var m = new ToyMesh();
            m.Post(Metal, 0, .15f, 0, .31f, .25f, .30f);
            m.Post(Iron, 0, .44f, 0, .195f, .125f, .5f);
            m.Post(Metal, 0, 1.83f, 0, .092f, .07f, 2.55f);
            m.Post(Brass, 0, .77f, 0, .13f, .13f, .12f);
            m.Post(Iron, 0, 2.92f, 0, .15f, .45f, .22f, 8);
            m.Post(0xFFDA87, 0, 3.36f, 0, .31f, .39f, .68f, 8);
            m.Post(Metal, 0, 3.81f, 0, .56f, .14f, .28f, 8);
            m.Ball(Brass, 0, 4f, 0, .21f, .26f, .21f);
            for (int i=0;i<4;i++) m.Post(Iron,i<2?-.25f:.25f,3.34f,i%2==0?-.25f:.25f,.029f,.029f,.69f,6);
            return m;
        }

        public static ToyMesh Tree(int kind)
        {
            var m = new ToyMesh();
            m.Post(0x735042,0,1.02f,0,.23f,.145f,2.04f,9);
            m.Post(Wood,.26f,1.41f,0,.11f,.089f,.9f,8,0,-40);
            m.Post(0x516E66,0,.075f,0,1.02f,.98f,.15f,12);
            m.Post(Grass,0,.175f,0,.875f,.82f,.09f);
            int light = kind==0 ? 0x8BC95E : kind==1 ? 0x69CDB2 : 0xF39080;
            int dark = kind==0 ? 0x389563 : kind==1 ? 0x238C7D : 0xCD525B;
            int mid = kind==0 ? 0x5DB659 : kind==1 ? 0x44B39A : 0xEF746E;
            m.Ball(dark,0,2.22f,0,2.44f,2.21f,2.35f,10);
            m.Ball(mid,-.38f,2.81f,-.28f,2.02f,1.96f,1.82f);
            m.Ball(mid,.65f,2.56f,.32f,1.95f,2.05f,2f,10);
            m.Ball(light,-.2f,3.36f,.17f,1.89f,1.82f,1.86f);
            m.Ball(light,.7f,3.02f,-.53f,1.33f,1.26f,1.32f);
            for(int i=0;i<6;i++)
            {
                float a = i * 2.39996f;
                m.Ball(i%2==0? mid:light, Mathf.Cos(a)*.53f,.31f,Mathf.Sin(a)*.53f,.43f,.45f,.48f,6);
            }
            return m;
        }

        public static ToyMesh FlowerBox()
        {
            var m = new ToyMesh();
            m.Box(0xBE6644,0,.27f,0,2.8f,.54f,.89f,.09f);
            m.Box(0xF9A05A,0,.51f,0,2.92f,.18f,.97f);
            for(int i=0;i<7;i++)
            {
                float x = (i-3)*.38f;
                m.Ball(i%2==0?0x3AA165:0x70C75E,x,.71f,0,.71f,.6f,.83f,7);
                m.Ball(i%3==0?Ivory:i%3==1?Brass:Red,x,.94f,.16f*Mathf.Sin(i*8f),.23f,.26f,.23f,7);
                m.Ball(i%2==0?Brass:Ivory,x+.13f,.83f,-.3f,.16f,.18f,.18f,6);
            }
            return m;
        }

        public static ToyMesh Shop(int style)
        {
            var m = new ToyMesh();
            int paint = style==0 ? 0xF36A4C : style==1 ? 0x168994 : 0x8175AA;
            int dark = style==0 ? 0xAB4537 : style==1 ? 0x19616B : 0x544A7B;
            m.Box(Ivory,0,1.72f,0,5.96f,3.44f,4.95f,.14f);
            m.Box(0xC77B51,0,.24f,0,6.05f,.46f,5.0f);
            for(int i=-1;i<=1;i++)
            {
                float x=i*1.91f, height=i==0?2.1f:1.48f;
                float y=i==0?1.04f:1.38f;
                m.Box(dark,x,y,-2.48f,1.61f,height+.18f,.18f,.05f);
                m.Box(0x91CFD6,x,y,-2.59f,1.4f,height,.06f);
                m.Box(Ivory,x,y,-2.63f,.065f,height,.035f);
                m.Box(Ivory,x,y+.21f,-2.634f,1.41f,.065f,.035f);
                if(i!=0) m.Box(0xEFBB82,x,.65f,-2.71f,1.78f,.18f,.47f);
                else m.Ball(Brass,.53f,.9f,-2.69f,.14f,.14f,.14f);
            }
            for(int s=-1;s<=1;s+=2)
            for(int j=-1;j<=1;j+=2)
            {
                m.Box(dark,s*3,1.7f,j*1.1f,.13f,1.68f,1.48f);
                m.Box(0xA0DADA,s*3.08f,1.7f,j*1.1f,.07f,1.44f,1.29f);
                m.Box(Ivory,s*3.13f,1.72f,j*1.1f,.05f,1.46f,.076f);
                m.Box(Ivory,s*3.13f,1.7f,j*1.1f,.05f,.076f,1.38f);
            }
            m.Box(dark,0,3.41f,0,6.45f,.32f,5.48f,.08f);
            for(int s=-1;s<=1;s+=2)
            {
                m.Box(paint,0,4.11f,s*1.31f,6.51f,.31f,3.07f,.09f,25*s);
                for(int i=-5;i<=5;i++)
                    m.Box(paint,i*.58f,4.28f,s*1.32f,.093f,.081f,3.04f,.032f,25*s);
            }
            m.Box(dark,0,4.83f,0,6.62f,.22f,.33f,.07f);
            m.Box(0xC16343,1.76f,4.54f,.9f,.79f,1.35f,.8f,.06f);
            m.Box(Ivory,1.76f,5.23f,.9f,1,.24f,.98f);
            m.Box(Metal,1.76f,5.357f,.9f,.62f,.05f,.61f);
            for(int j=0;j<11;j++)
            {
                int t=j%2==0?paint:Ivory;
                float x=(j-5)*.552f;
                m.Box(t,x,2.58f,-2.92f,.552f,.13f,1.2f,.02f,-23);
                m.Box(t,x,2.235f,-3.46f,.552f,.28f,.085f);
                m.Ball(t,x,2.10f,-3.46f,.55f,.25f,.088f,8);
            }
            return m;
        }

        public static ToyMesh Clock()
        {
            var m = new ToyMesh();
            m.Box(Metal,0,.25f,0,3.55f,.5f,3.55f,.1f);
            m.Box(Ivory,0,2.5f,0,2.85f,4.84f,2.85f,.11f);
            m.Box(0xDA7650,0,1.03f,0,3,.22f,3);
            m.Box(Pine,0,4.78f,0,3.27f,.34f,3.27f);
            m.Post(0x219B88,0,5.85f,0,2.75f,.18f,2,4);
            m.Ball(Brass,0,6.97f,0,.46f,.56f,.46f);
            m.Post(Metal,0,3.27f,-1.49f,1.19f,1.19f,.25f,24,90);
            m.Post(0xFFF4CA,0,3.27f,-1.65f,1.07f,1.07f,.12f,24,90);
            for(int i=0;i<12;i++)
            {
                float a=i*Mathf.PI/6;
                m.Ball(Metal,Mathf.Sin(a)*.87f,3.27f+Mathf.Cos(a)*.87f,-1.737f,.089f,.089f,.05f,6);
            }
            m.Box(Metal,-.21f,3.44f,-1.77f,.11f,.67f,.084f,.02f,0,0,49);
            m.Box(Metal,.28f,3.49f,-1.77f,.095f,.84f,.08f,.02f,0,0,-51);
            m.Ball(Red,0,3.27f,-1.84f,.25f,.25f,.13f);
            return m;
        }
    }
}
