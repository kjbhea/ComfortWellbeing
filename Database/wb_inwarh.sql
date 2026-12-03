-- 입고관리
CREATE TABLE `wb_inwarh` (
  `AplDate`    varchar(8)  NOT NULL COMMENT '입고일자',
  `HerbCd`     varchar(10) NOT NULL COMMENT '영양제 코드',
  `IWarhCnt`   int DEFAULT NULL     COMMENT '입고량',
  `IWarhAmt`   int DEFAULT NULL     COMMENT '입고단가',
  `RegDate`    varchar(8)  DEFAULT NULL COMMENT '생성일자',
  `RegTime`    varchar(6)  DEFAULT NULL COMMENT '생성시간',
  `ModifyDate` varchar(8)  DEFAULT NULL COMMENT '수정일자',
  `ModifyTime` varchar(6)  DEFAULT NULL COMMENT '수정시간',
  PRIMARY KEY (`AplDate`, `HerbCd`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci COMMENT='입고관리';
