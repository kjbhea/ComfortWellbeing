-- 환자메모
CREATE TABLE `wb_patmemo` (
  `PtNo`       varchar(8)    NOT NULL COMMENT '환자번호',
  `Memo`       varchar(4000) DEFAULT NULL COMMENT '메모',
  `RegDate`    varchar(8)    DEFAULT NULL COMMENT '생성일자',
  `RegTime`    varchar(6)    DEFAULT NULL COMMENT '생성시간',
  `ModifyDate` varchar(8)    DEFAULT NULL COMMENT '수정일자',
  `ModifyTime` varchar(6)    DEFAULT NULL COMMENT '수정시간',
  PRIMARY KEY (`PtNo`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci COMMENT='환자메모';
