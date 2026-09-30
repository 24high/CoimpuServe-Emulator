
########## FUNC @ 0x1276bc6c ########## (GhidraScript)  

byte * FUN_1276bc6c(int *param_1,undefined4 param_2,undefined4 param_3,undefined4 param_4)

{
  int iVar1;
  byte bVar2;
  byte bVar3;
  int iVar4;
  byte *pbVar5;
  uint uVar6;
  undefined4 uVar7;
  
                    /* 0x2bc6c  256   */
  iVar1 = *param_1;
  func_0x1276848c(iVar1,1,0x34);
  func_0x12768612(iVar1,param_2);
  func_0x127684dc(iVar1,param_3);
  func_0x1276857e(iVar1,param_4);
  func_0x1276878f(iVar1);
  iVar4 = func_0x12768a42(iVar1,1,0x34,0x35);
  if (iVar4 == 0) {
    pbVar5 = (byte *)0x0;
  }
  else if (*(short *)(iVar1 + 0x3c) == 0) {
    pbVar5 = (byte *)0x0;
  }
  else {
    bVar2 = func_0x12769141(iVar1);
    pbVar5 = (byte *)func_0x12743bb8((bVar2 - 1) * 0x20 + 0x21);
    if (pbVar5 == (byte *)0x0) {
      *(undefined4 *)(iVar1 + 4) = 0x500;
      pbVar5 = (byte *)0x0;
    }
    else {
      *pbVar5 = bVar2;
      for (bVar2 = 0; bVar2 < *pbVar5; bVar2 = bVar2 + 1) {
        uVar6 = func_0x12769141(iVar1);
        *(uint *)(pbVar5 + (uint)bVar2 * 0x20 + 1) = uVar6 & 0xff;
        bVar3 = func_0x12769141(iVar1);
        *(uint *)(pbVar5 + (uint)bVar2 * 0x20 + 5) = bVar3 & 7;
        *(uint *)(pbVar5 + (uint)bVar2 * 0x20 + 9) = bVar3 & 8;
        *(uint *)(pbVar5 + (uint)bVar2 * 0x20 + 0xd) = bVar3 & 0x10;
        *(uint *)(pbVar5 + (uint)bVar2 * 0x20 + 0x11) = bVar3 & 0x20;
        *(uint *)(pbVar5 + (uint)bVar2 * 0x20 + 0x15) = bVar3 & 0x40;
        uVar7 = func_0x127692a1(iVar1);
        *(undefined4 *)(pbVar5 + (uint)bVar2 * 0x20 + 0x19) = uVar7;
        if (*(int *)(pbVar5 + (uint)bVar2 * 0x20 + 0x15) != 0) {
          uVar7 = func_0x127692a1(iVar1);
          *(undefined4 *)(pbVar5 + (uint)bVar2 * 0x20 + 0x1d) = uVar7;
        }
      }
    }
  }
  return pbVar5;
}

 (GhidraScript)  

########## FUNC @ 0x1277b3ef ########## (GhidraScript)  

undefined4 * FUN_1277b3ef(int param_1,undefined4 param_2)

{
  undefined1 uVar1;
  int iVar2;
  undefined4 uVar3;
  undefined2 *puVar4;
  undefined1 auStack_10 [4];
  byte bStack_c;
  undefined4 *puStack_8;
  
                    /* 0x3b3ef  368   */
  func_0x1276848c(param_1,6,0x34);
  func_0x12768522(param_1,param_2);
  func_0x1276878f(param_1);
  iVar2 = func_0x12768a42(param_1,6,0x34,0x35);
  if (iVar2 == 0) {
    puStack_8 = (undefined4 *)0x0;
  }
  else {
    puStack_8 = (undefined4 *)func_0x12743bb8(0x12);
    if (puStack_8 == (undefined4 *)0x0) {
      *(undefined4 *)(param_1 + 4) = 0x500;
      puStack_8 = (undefined4 *)0x0;
    }
    else {
      func_0x12769191(param_1);
      uVar3 = func_0x127692a1(param_1);
      *puStack_8 = uVar3;
      uVar1 = func_0x12769141(param_1);
      *(undefined1 *)(puStack_8 + 1) = uVar1;
      puVar4 = (undefined2 *)func_0x12769367(auStack_10,param_1);
      *(undefined2 *)((int)puStack_8 + 5) = *puVar4;
      *(undefined1 *)((int)puStack_8 + 7) = *(undefined1 *)(puVar4 + 1);
      uVar1 = func_0x12769141(param_1);
      *(undefined1 *)(puStack_8 + 2) = uVar1;
      uVar3 = func_0x12743bb8(*(undefined1 *)(puStack_8 + 2));
      *(undefined4 *)((int)puStack_8 + 9) = uVar3;
      if ((*(char *)(puStack_8 + 2) == '\0') || (*(int *)((int)puStack_8 + 9) != 0)) {
        for (bStack_c = 0; bStack_c < *(byte *)(puStack_8 + 2); bStack_c = bStack_c + 1) {
          uVar1 = func_0x12769141(param_1);
          *(undefined1 *)((uint)bStack_c + *(int *)((int)puStack_8 + 9)) = uVar1;
        }
        uVar1 = func_0x12769141(param_1);
        *(undefined1 *)((int)puStack_8 + 0xd) = uVar1;
        uVar3 = func_0x12743bb8((uint)*(byte *)((int)puStack_8 + 0xd) << 2);
        *(undefined4 *)((int)puStack_8 + 0xe) = uVar3;
        if ((*(char *)((int)puStack_8 + 0xd) == '\0') || (*(int *)((int)puStack_8 + 0xe) != 0)) {
          for (bStack_c = 0; bStack_c < *(byte *)((int)puStack_8 + 0xd); bStack_c = bStack_c + 1) {
            uVar3 = func_0x127692a1(param_1);
            *(undefined4 *)(*(int *)((int)puStack_8 + 0xe) + (uint)bStack_c * 4) = uVar3;
          }
        }
        else {
          *(undefined4 *)(param_1 + 4) = 0x500;
          puStack_8 = (undefined4 *)0x0;
        }
      }
      else {
        *(undefined4 *)(param_1 + 4) = 0x500;
        puStack_8 = (undefined4 *)0x0;
      }
    }
  }
  return puStack_8;
}

 (GhidraScript)  
INFO  REPORT: Save succeeded for processed file: /CCTN240C.DLL (HeadlessAnalyzer)  
