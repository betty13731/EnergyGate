<?php
class Model_Period extends Zend_Db_Table
{

    protected $_name = 'power';
 

    public function fetchEntries()
    {
        //$sql = $this->select()->from(array($this->_name))->order('inquiry_datetimestamp DESC');
	//return  $this->fetchAll($sql);
        $row = $this->getMinMaxEntrie();
        //Zend_Debug::dump($row,'ee');
        $BeginMonth = date("Y-m-01", strtotime($row->min));
        $EndMonth   = date("Y-m-01", strtotime($row->max));
        $result = array();
        $result[] = $EndMonth;
        //echo $BeginMonth.' '.$EndMonth;
        do {
          $EndMonth = date("Y-m-d", strtotime($EndMonth . "-1 month"));
          $result[] = $EndMonth;
          //Zend_Debug::dump($EndMonth,'for');
        }
        while ( $BeginMonth < $EndMonth);
        //Zend_Debug::dump($result,'123456789');
        //$Month = date("Y-m-d", strtotime($ToDayDate . "-1 month"));
        return $result;

    }

    public function getMinMaxEntrie()
    {
 
        $sql = $this->getAdapter()->select()->from(array($this->_name),array('max'=>'MAX(datetimestamp)','min'=>'MIN(datetimestamp)'));
	return  $this->getAdapter()->query($sql)->fetchObject();
    }
    public function getMinEntrie()
    {
        $sql = $this->getAdapter()->select()->from(array($this->_name),array('min'=>'MIN(datetimestamp)'));
	return  $this->getAdapter()->query($sql)->fetchObject();
    }

}