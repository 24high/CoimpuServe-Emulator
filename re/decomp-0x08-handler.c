
########## FUNC @ 0x12766c13 ########## (GhidraScript)  

void FUN_12766c13(undefined4 *param_1)

{
  undefined1 auStack_1c [4];
  uint uStack_18;
  int iStack_14;
  undefined4 *puStack_10;
  byte bStack_c;
  undefined4 uStack_8;
  
                    /* 0x26c13  176   */
  bStack_c = func_0x12769141(param_1);
  switch(bStack_c) {
  case 1:
    uStack_8._0_2_ = 3;
    break;
  case 2:
    uStack_8._0_2_ = 4;
    break;
  case 3:
    uStack_8._0_2_ = 2;
    break;
  default:
    uStack_8._0_2_ = -1;
    break;
  case 6:
    uStack_8._0_2_ = 1;
    break;
  case 7:
    uStack_8._0_2_ = 3;
    break;
  case 8:
    uStack_8._0_2_ = 0;
    break;
  case 9:
    uStack_8._0_2_ = 2;
    break;
  case 10:
    uStack_8._0_2_ = 2;
    break;
  case 0xb:
    uStack_8._0_2_ = 1;
  }
  puStack_10 = param_1;
  uStack_18 = (uint)bStack_c;
  iStack_14 = (int)(short)uStack_8;
  SendMessageA(*param_1,0x400,0x510,auStack_1c);
  uStack_8 = CONCAT22(uStack_8._2_2_,(short)iStack_14);
  if ((short)iStack_14 < 1) {
    func_0x12765cf0(param_1,*(undefined1 *)((int)param_1 + 0x22),8,0,0);
  }
  else {
    func_0x1276848c(param_1,*(undefined1 *)((int)param_1 + 0x22),8);
    func_0x127684dc(param_1,uStack_8);
    func_0x1276878f(param_1);
  }
  return;
}

 (GhidraScript)  
INFO  REPORT: Save succeeded for processed file: /CCTN240C.DLL (HeadlessAnalyzer)  
