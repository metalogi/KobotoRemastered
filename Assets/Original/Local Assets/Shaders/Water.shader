Shader "Water" 
{
	
    Properties 
    {
          _MainTex ("Base (RGBA)", 2D) = "white" { }
          _Tint("TintColor", Color) =(1,1,1,1)
         _alphTest("Alpha Test", Range (0, 1)) = 0.5
         //_Ref("Ref", 2D) = "white" {TexGen SphereMap}
    }
    // The Queue tag was inside the Pass, where Unity ignores it, so the water drew among the
    // solid objects; in the SubShader it draws after them, so what is under the water, and
    // the reflections (WaterReflection), show through it.
    SubShader
     { 
        Tags { "Queue" = "Transparent+10" }
        Pass {
  			AlphaTest Greater [_alphTest]
        	Blend SrcAlpha OneMinusSrcAlpha	
        	
        
            SetTexture[_MainTex]
            	{
            		constantColor[_Tint]
            		Combine constant, texture*constant
            	
          		}
          	//	SetTexture[_Ref]
          	//	{
          	//		Combine texture*previous
          	//	}
          	 }
            
        
     }
}